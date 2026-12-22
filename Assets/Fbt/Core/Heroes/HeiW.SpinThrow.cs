using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiW
    {
        public static float EffectiveTowWallSlamBonusAgiMult(Unit caster) =>
            TowUnitWallBonusAgiMult + (HeiTalents.HasHighVoltageWire(caster) ? HeiTalents.HighVoltageQ2WallBonusAgiMult : 0f);

        static float WrapPositive2Pi(float rad)
        {
            float twoPi = MathF.PI * 2f;
            rad %= twoPi;
            return rad < 0f ? rad + twoPi : rad;
        }

        static void ComputeSpinArc(float startAngle, Vector2 aimDir, out sbyte sign, out float totalArc)
        {
            float aimAngle = MathF.Atan2(aimDir.Y, aimDir.X);
            const float minSweep = 5.58505f; // 320 deg — always a full authoritative revolution before release
            const float idealSweep = 7.06858f; // 405 deg (~1.12 turns)
            float relCCW = aimAngle - MathF.PI * 0.5f;
            float dCCW = WrapPositive2Pi(relCCW - startAngle);
            float arcCCW = dCCW < minSweep ? dCCW + MathF.PI * 2f : dCCW;

            float relCW = aimAngle + MathF.PI * 0.5f;
            float dCW = WrapPositive2Pi(startAngle - relCW);
            float arcCW = dCW < minSweep ? dCW + MathF.PI * 2f : dCW;

            bool useCCW = MathF.Abs(arcCCW - idealSweep) <= MathF.Abs(arcCW - idealSweep);
            sign = useCCW ? (sbyte)1 : (sbyte)-1;
            totalArc = useCCW ? arcCCW : arcCW;
        }

        internal bool StartTowSpinThrow(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            if (isGroundPull)
                return StartGroundSpinThrow(sim, caster, aimPoint);
            if (!IsTowing || TowSpinActive || sim == null || caster == null || !caster.IsAlive)
                return false;

            Vector2 towedPos;
            if (TowTargetId >= 0)
            {
                var v = sim.GetUnit(TowTargetId);
                if (v == null || !v.IsAlive) return false;
                towedPos = v.Position;
            }
            else
            {
                var dp = sim.FindDynamicProp(TowPropId);
                if (dp == null || dp.State != DynamicPropState.Airborne) return false;
                towedPos = dp.Position;
            }

            Vector2 fallbackDir = VelXY.LengthSquared() > 25f ? Vector2.Normalize(VelXY) : Simulation.SafeForward(caster);
            Vector2 clampedAim = ClampTowThrowPoint(caster, aimPoint);
            // Pre-resolve the exact landing destination (including any tall building wall-slam stop & walkable settle)
            // RIGHT NOW so the ground reticle shown during the 0.54s whirl matches the real landing spot 1:1!
            Vector2 resolvedAim = ResolveAirThrowDestination(sim, caster.Position, clampedAim, TowStartZone, TowStartComponent,
                settleWalkable: true, out bool hitObstacle, stopOnAnyObstacle: false);
            Vector2 aimDir = Simulation.SafeDirection(caster.Position, resolvedAim, fallbackDir, out _);
            Vector2 rel = towedPos - caster.Position;
            float startRadius = Math.Clamp(rel.Length(), 20f, 1800f);
            float startAngle = rel.LengthSquared() > 1f
                ? MathF.Atan2(rel.Y, rel.X)
                : MathF.Atan2(-aimDir.Y, -aimDir.X);
            ComputeSpinArc(startAngle, aimDir, out sbyte sign, out float totalArc);

            // Cleanly detach any active grapple wire into suspended mid-air Gliding so Hei completes the full
            // 0.54 s 360-deg hammer-throw right in open air without rocketing past the target or landing early!
            bool hadWire = IsWireAttached;
            State = HeiGrappleState.Gliding;
            AnchorUnitId = -1;
            WireTension = 0f;
            PhaseTime = 0f;
            hasGlideSteer = false;
            float gZ = GroundAt(sim, caster.Position);
            CurZ = MathF.Max(CurZ, gZ + 145f);
            VelZ = MathF.Max(VelZ, 240f);
            float spd = VelXY.Length();
            if (spd > 460f)
                VelXY = (VelXY / spd) * 460f;
            if (hadWire)
            {
                int wIdx = caster.abilities.IndexOf(this);
                if (wIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, wIdx, position: caster.Position, secondaryId: CueRelease);
            }

            TowSpinActive = true;
            TowSpinElapsed = 0f;
            TowSpinDuration = TowSpinDurationConst;
            var q = HeiQ.Of(caster);
            if (q != null)
            {
                if (q.Recast != null)
                {
                    q.Recast.LastCastTick = sim.Tick;
                    q.Recast.LastCastTargetId = -1;
                }
                float spinFloor = TowSpinDurationConst + 0.12f;
                if (TowTargetId >= 0 && sim.IsAuthority && sim.GetUnit(TowTargetId) is Unit spinVictim
                    && HeiWireTetherModifier.Of(spinVictim, caster) is HeiWireTetherModifier spinTether)
                    spinTether.Remaining = spinFloor;
                q.RecastRemaining = MathF.Max(q.RecastRemaining, spinFloor);
            }
            TowSpinStartAngle = startAngle;
            TowSpinTotalArc = totalArc;
            TowSpinStartRadius = startRadius;
            TowSpinAngle = startAngle;
            TowSpinSign = sign;
            TowSpinAimDir = aimDir;
            TowSpinAimPoint = resolvedAim;
            TowSpinReelElapsed = 0f;
            TowSpinReelDuration = 0f;
            TowSpinReelStartPos = towedPos;
            TowSpinFromGround = false;
            TowSpinHitWall = hitObstacle;

            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueTowSpinStart);
            return true;
        }

        internal bool StartGroundSpinThrow(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            if (TowSpinActive || sim == null || caster == null || !caster.IsAlive)
                return false;
            var q = HeiQ.Of(caster);
            var recast = q?.Recast;
            if (q == null || recast == null || !q.HasActiveTether)
                return false;
            int recastIdx = caster.abilities.IndexOf(recast);
            if (caster.LastExecuteTick != sim.Tick || caster.LastExecuteAbility != recastIdx)
            {
                recast.LastCastTick = sim.Tick;
                recast.LastCastTargetId = -1;
            }

            bool hadWire = IsWireAttached;
            Vector2 towedPos;
            int victimId = -1;
            int propId = -1;
            float initialTowZ;

            if (q.HasActiveUnitTether)
            {
                var victim = q.GetTetheredTarget(sim, caster);
                if (victim == null || !victim.IsAlive || victim.Kind == UnitKind.Ward)
                {
                    q.ClearTether(sim, caster);
                    return false;
                }

                var dirToVictim = Simulation.SafeDirection(caster.Position, victim.Position, caster.Facing, out _);
                Simulation.Face(caster, dirToVictim, instant: true);

                int qIdx = caster.abilities.IndexOf(q);
                if (qIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, qIdx, position: victim.Position, secondaryId: HeiQ.CuePull);

                if (!sim.CanAffect(caster, victim, isDirect: true))
                {
                    q.ClearTether(sim, caster);
                    return false;
                }

                int level = Simulation.BoostCombatLevel(caster, recast.CombatLevel, out int clampDelta);
                float yankRawDmg = caster.Agility * 0.25f * HeiQ.EffectiveQDamageScale(caster);
                float estDmg = sim.EstimateHitDamage(caster, victim, yankRawDmg, magical: true);
                Ability strikeAbility = (Ability)recast ?? this;
                using (sim.Acting(caster, strikeAbility))
                {
                    var def = sim.ResolveDefense(victim, level, dirToVictim, caster.Position,
                        canParry: false, out _, isProjectile: false, blockedDamage: estDmg,
                        attackerAbility: strikeAbility, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried)
                    {
                        q.ClearTether(sim, caster);
                        return false;
                    }

                    float preHp = victim.Health;
                    float dealt = 0f;
                    int prevStrikeLevel = strikeLevel;
                    strikeLevel = level;
                    try
                    {
                        if (sim.IsAuthority && yankRawDmg > 0f)
                        {
                            var prevSource = sim.activeDamageSource;
                            sim.activeDamageSource = DamageSourceKind.Ability;
                            try { dealt = sim.ApplyMagicalDamage(caster, victim, yankRawDmg, isDirect: true); }
                            finally { sim.activeDamageSource = prevSource; }
                        }
                        var tether = HeiWireTetherModifier.Of(victim, caster);
                        if (sim.WasHitCountered(caster, victim, dealt)
                            || !sim.CanDisplaceAfterHit(caster, victim, preHp, estDmg)
                            || !Simulation.CanGrabEnemy(sim, caster, victim, level, clampDelta)
                            || sim.IsSkillControlIntercepted(caster, victim, strikeAbility)
                            || (tether != null && sim.IsStunBlocked(victim, caster, tether)))
                        {
                            q.ClearTether(sim, caster);
                            return false;
                        }
                    }
                    finally { strikeLevel = prevStrikeLevel; }
                }

                var spinTether = HeiWireTetherModifier.Of(victim, caster);
                recast.RipFromHeiWeb(sim, caster, victim);
                float preDist = Vector2.Distance(caster.Position, victim.Position);
                float preReelSpeed = MathF.Max(1600f, recast.PullSpeed * 0.45f);
                float preReelDur = preDist > TowSpinTargetRadius + 30f
                    ? Math.Clamp((preDist - TowSpinTargetRadius) / preReelSpeed, 0.12f, 0.34f)
                    : 0f;
                if (sim.IsAuthority)
                {
                    sim.DisplaceUnit(victim, source: recast);
                    victim.MoveTarget = null;
                    victim.AttackWardId = -1;
                    victim.AttackSwingRemaining = 0f;
                    victim.Knockback = null;
                    if (spinTether != null)
                    {
                        spinTether.IsTowed = true;
                        spinTether.Remaining = preReelDur + TowSpinDurationConst + 0.12f;
                        sim.NotifyUnitStunned(victim, caster, spinTether);
                    }
                }
                q.RecastRemaining = MathF.Max(q.RecastRemaining, TowMinRemaining);
                victimId = victim.Id;
                towedPos = victim.Position;
                initialTowZ = GroundAt(sim, towedPos) + sim.UnitHeight(victim);
            }
            else if (q.HasActivePropTether)
            {
                propId = q.TetheredPropId;
                if (!sim.IsMapPropAvailable(propId)
                    || !sim.TryGetMapPropInfo(propId, out var kind, out towedPos, out _, out _)
                    || !MapPropDef.IsPullableKind(kind)
                    || (q.TetherBreakRange > 0f && Vector2.Distance(caster.Position, towedPos) > q.TetherBreakRange))
                {
                    q.ClearTether(sim, caster);
                    return false;
                }

                var dp = sim.BeginPropCarry(propId, caster);
                if (dp == null)
                {
                    q.ClearTether(sim, caster);
                    return false;
                }
                sim.ElectrifyMapProp(propId, caster, q.PropElectrifyDuration, q.PropShockRange,
                    q.RawPropShockDamage(caster), q.PropShockStun,
                    shockSlowPercent: q.PropShockSlowPercent, shockSlowDuration: q.PropShockSlowDuration);
                q.RecastRemaining = MathF.Max(q.RecastRemaining, TowMinRemaining);

                var dirToProp = Simulation.SafeDirection(caster.Position, towedPos, caster.Facing, out _);
                Simulation.Face(caster, dirToProp, instant: true);

                int qIdx = caster.abilities.IndexOf(q);
                if (qIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, qIdx, position: towedPos, secondaryId: HeiQ.CuePropPull);
                initialTowZ = GroundAt(sim, towedPos) + dp.CurrentHeight;
            }
            else
            {
                return false;
            }

            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                sim.Nav.ResolveZoneAndComponent(caster.Position, out byte cz, out ushort cc);
                StartZone = cz;
                StartComponent = cc;
                sim.Nav.ResolveZoneAndComponent(towedPos, out TowStartZone, out TowStartComponent);
            }
            else
            {
                TowStartZone = 0;
                TowStartComponent = 0;
            }

            State = HeiGrappleState.GroundSpin;
            AnchorUnitId = -1;
            isGroundPull = false;
            WireTension = 0f;
            PhaseTime = 0f;
            hasGlideSteer = false;
            caster.MoveTarget = null;
            VelXY = Vector2.Zero;
            VelZ = 0f;
            CurZ = GroundAt(sim, caster.Position);
            if (hadWire)
            {
                int wIdx = caster.abilities.IndexOf(this);
                if (wIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, wIdx, position: caster.Position, secondaryId: CueRelease);
            }

            TowTargetId = victimId;
            TowPropId = propId;
            TowZ = initialTowZ;
            TowVelXY = Vector2.Zero;
            TowLength = MathF.Max(TowMinLength, Vector2.Distance(caster.Position, towedPos));
            ThrownHitMask = 0UL;

            Vector2 fallbackDir = Simulation.SafeForward(caster);
            Vector2 clampedAim = ClampTowThrowPoint(caster, aimPoint);
            Vector2 resolvedAim = ResolveAirThrowDestination(sim, caster.Position, clampedAim, TowStartZone, TowStartComponent,
                settleWalkable: true, out bool hitObstacle, stopOnAnyObstacle: true);
            Vector2 aimDir = Simulation.SafeDirection(caster.Position, resolvedAim, fallbackDir, out _);
            Vector2 rel = towedPos - caster.Position;
            float dist = rel.Length();
            float startAngle = rel.LengthSquared() > 1f
                ? MathF.Atan2(rel.Y, rel.X)
                : MathF.Atan2(-aimDir.Y, -aimDir.X);
            ComputeSpinArc(startAngle, aimDir, out sbyte sign, out float totalArc);

            float reelSpeed = propId >= 0
                ? MathF.Max(1400f, recast.PropPullSpeed * 0.56f)
                : MathF.Max(1600f, recast.PullSpeed * 0.45f);
            bool needsReel = dist > TowSpinTargetRadius + 30f;
            float reelDur = needsReel
                ? Math.Clamp((dist - TowSpinTargetRadius) / reelSpeed, 0.12f, 0.34f)
                : 0f;

            TowSpinActive = true;
            TowSpinElapsed = 0f;
            TowSpinDuration = TowSpinDurationConst;
            TowSpinStartAngle = startAngle;
            TowSpinTotalArc = totalArc;
            TowSpinStartRadius = needsReel ? TowSpinTargetRadius : Math.Clamp(dist, 40f, TowSpinTargetRadius + 30f);
            TowSpinAngle = startAngle;
            TowSpinSign = sign;
            TowSpinAimDir = aimDir;
            TowSpinAimPoint = resolvedAim;
            TowSpinReelElapsed = 0f;
            TowSpinReelDuration = reelDur;
            TowSpinReelStartPos = towedPos;
            TowSpinFromGround = true;
            TowSpinHitWall = hitObstacle;

            if (!needsReel)
            {
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueTowSpinStart);
            }
            return true;
        }

        void StepGroundSpin(Simulation sim, Unit caster, float dt)
        {
            CurZ = GroundAt(sim, caster.Position);
            VelXY = Vector2.Zero;
            VelZ = 0f;
            if (!IsTowing || !TowSpinActive)
            {
                State = HeiGrappleState.Idle;
                return;
            }
            StepTow(sim, caster, dt);
            if (State == HeiGrappleState.GroundSpin && (!IsTowing || !TowSpinActive))
                State = HeiGrappleState.Idle;
        }

        void StepTowSpin(Simulation sim, Unit caster, Unit victim, DynamicMapProp prop, float subDt)
        {
            if (TowSpinReelActive)
            {
                TowSpinReelElapsed += subDt;
                float rDur = MathF.Max(0.04f, TowSpinReelDuration);
                float ru = Math.Clamp(TowSpinReelElapsed / rDur, 0f, 1f);
                float rEase = ru * ru * (3f - 2f * ru);
                Vector2 orbitEntry = caster.Position + new Vector2(MathF.Cos(TowSpinStartAngle), MathF.Sin(TowSpinStartAngle)) * TowSpinStartRadius;
                Vector2 rPrev = victim != null ? victim.Position : prop.Position;
                Vector2 rNext = ClampInsideZone(sim, rPrev, Vector2.Lerp(TowSpinReelStartPos, orbitEntry, rEase));
                Vector2 rVel = (rNext - rPrev) / subDt;
                TowVelXY = Vector2.Lerp(TowVelXY, rVel, 1f - MathF.Exp(-18f * subDt));

                float refG = GroundAt(sim, caster.Position);
                float liftTarget = refG + 86f;
                TowZ = MathF.Max(refG + 20f, TowZ + (liftTarget - TowZ) * (1f - MathF.Exp(-14f * subDt)));

                if (Simulation.TryDirection(caster.Position, rNext, out var toIncoming, out _))
                    Simulation.Face(caster, toIncoming, instant: true);

                if (victim != null)
                {
                    victim.Position = rNext;
                    victim.MoveTarget = null;
                    victim.Knockback = null;
                    if (Simulation.TryDirection(rNext, caster.Position, out var toHei, out _))
                        Simulation.Face(victim, toHei, instant: true);
                }
                else if (prop != null)
                {
                    float propGround = GroundAt(sim, rNext);
                    float aboveGround = MathF.Max(20f, TowZ - propGround);
                    sim.UpdateCarriedProp(prop.Id, rNext, aboveGround, prop.YawRad + 2.6f * subDt);
                    StepPropReelCollisions(sim, caster, prop, rPrev, rNext);
                }

                if (!TowSpinReelActive)
                {
                    int idx = caster.abilities.IndexOf(this);
                    if (idx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueTowSpinStart);
                }
                return;
            }

            float dur = MathF.Max(0.05f, TowSpinDuration);
            // Launch on the tick AFTER the final u = 1.0 orbit pose has been rendered so sub-tick interpolation
            // arrives seamlessly at the exact release position & height (zero 1-tick jump even at 0.1x slow-mo).
            if (TowSpinElapsed >= dur - 1e-4f)
            {
                ExecuteTowSpinThrow(sim, caster);
                return;
            }
            TowSpinElapsed += subDt;
            float u = Math.Clamp(TowSpinElapsed / dur, 0f, 1f);
            // Smooth weighted hammer-throw pickup (zero sideways jerk out of reel-in) building to explosive peak whip at release.
            float ease = 0.12f * u + 0.88f * u * u;
            float angle = TowSpinStartAngle + TowSpinSign * TowSpinTotalArc * ease;
            TowSpinAngle = angle;

            float pullIn = Math.Clamp(u / 0.38f, 0f, 1f);
            pullIn = pullIn * pullIn * (3f - 2f * pullIn);
            float stretch = Math.Clamp((u - 0.38f) / 0.62f, 0f, 1f);
            float radius = TowSpinStartRadius + (TowSpinTargetRadius - TowSpinStartRadius) * pullIn
                + (TowSpinReleaseRadius - TowSpinTargetRadius) * (stretch * stretch);
            Vector2 orbitPos = caster.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;

            Vector2 prevPos = victim != null ? victim.Position : prop.Position;
            Vector2 nextPos = ClampInsideZone(sim, prevPos, orbitPos);
            Vector2 instVel = (nextPos - prevPos) / subDt;
            TowVelXY = Vector2.Lerp(TowVelXY, instVel, 1f - MathF.Exp(-18f * subDt));

            // Tilted 3D hammer-throw swing plane anchored to Hei's ground reference (immune to rooftop/curb Z spikes).
            float releaseAngle = TowSpinStartAngle + TowSpinSign * TowSpinTotalArc;
            float orbitTiltZ = MathF.Cos((angle - releaseAngle) * TowSpinSign) * (TowSpinFromGround ? 26f : 44f);
            float refGround = GroundAt(sim, caster.Position);
            float heiAbove = MathF.Max(0f, CurZ - refGround);
            float targetZ = TowSpinFromGround
                ? refGround + 96f + orbitTiltZ
                : refGround + MathF.Max(105f, heiAbove * 0.92f + 24f + orbitTiltZ);
            TowZ = MathF.Max(refGround + 45f, TowZ + (targetZ - TowZ) * (1f - MathF.Exp(-16f * subDt)));

            if (victim != null)
            {
                victim.Position = nextPos;
                victim.MoveTarget = null;
                victim.Knockback = null;
                if (Simulation.TryDirection(nextPos, caster.Position, out var toHei, out _))
                    Simulation.Face(victim, toHei, instant: true);
            }
            else if (prop != null)
            {
                float propGround = GroundAt(sim, nextPos);
                float aboveGround = MathF.Max(20f, TowZ - propGround);
                sim.UpdateCarriedProp(prop.Id, nextPos, aboveGround, angle + TowSpinSign * MathF.PI * 0.5f);
            }
        }

        void MarkThrownHit(Simulation sim, Unit u)
        {
            if (u == null) return;
            if (u.Id >= 0 && u.Id < 64) ThrownHitMask |= 1UL << u.Id;
            if (sim.GetSharedHealthPartner(u) is Unit partner && partner.Id >= 0 && partner.Id < 64)
                ThrownHitMask |= 1UL << partner.Id;
        }

        void StepPropReelCollisions(Simulation sim, Unit caster, DynamicMapProp prop, Vector2 prevPos, Vector2 nextPos)
        {
            if (sim == null || !sim.IsAuthority || caster == null || prop == null) return;
            var q = HeiQ.Of(caster);
            var recast = q?.Recast;
            if (q == null || recast == null) return;
            float hitR = Math.Clamp(prop.Radius + 46f, 64f, 155f);
            float hitR2 = hitR * hitR;
            bool heavy = MapPropDef.IsHeavyPullableKind(prop.Kind);
            float rawDmg = caster.Agility * (heavy ? recast.PropHeavyAgiMult : recast.PropLightAgiMult);
            float stunDur = heavy ? recast.PropHeavyStun : recast.PropLightStun;
            if (!TowSpinFromGround)
            {
                rawDmg *= HeiTalents.AirPropThrowDamageMultiplier;
                stunDur += HeiTalents.AirPropThrowStunBonus;
            }
            Vector2 moveDir = Simulation.SafeDirection(prevPos, nextPos, Simulation.SafeForward(caster), out _);
            var units = sim.Units;
            int qIdx = caster.abilities.IndexOf(q);
            Ability strikeAbility = (Ability)recast ?? this;
            int level = recast.EffectiveCombatLevel(caster);
            using (sim.Acting(caster, strikeAbility))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var target = units[i];
                    if (target == null || !target.IsAlive || !target.IsTargetable
                        || target.Kind == UnitKind.Ward)
                        continue;
                    if (target.Id >= 0 && target.Id < 64 && (ThrownHitMask & (1UL << target.Id)) != 0UL)
                        continue;
                    var seg = nextPos - prevPos;
                    float segLenSq = seg.LengthSquared();
                    float proj = segLenSq > 1e-4f ? Math.Clamp(Vector2.Dot(target.Position - prevPos, seg) / segLenSq, 0f, 1f) : 0f;
                    var closest = prevPos + seg * proj;
                    if (Vector2.DistanceSquared(closest, target.Position) > hitR2)
                        continue;
                    if (!sim.CanHitEnemy(caster, target, isDirect: true))
                        continue;
                    MarkThrownHit(sim, target);

                    float preHp = target.Health;
                    float estDmg = sim.EstimateHitDamage(caster, target, rawDmg, magical: true);
                    var prevSource = sim.activeDamageSource;
                    int prevStrikeLevel = strikeLevel;
                    sim.activeDamageSource = DamageSourceKind.Ability;
                    strikeLevel = level;
                    float dealt;
                    try { dealt = sim.ApplyMagicalDamage(caster, target, rawDmg, isDirect: true); }
                    finally { sim.activeDamageSource = prevSource; strikeLevel = prevStrikeLevel; }
                    if (rawDmg > 0f && sim.WasHitCountered(caster, target, dealt)) continue;
                    if (target.IsAlive && target.IsTargetable && stunDur > 0f)
                        sim.ApplyModifier<StunModifier>(target, caster, stunDur, isDirect: true);
                    if (sim.CanDisplaceAfterHit(caster, target, preHp, dealt > 0f ? dealt : estDmg))
                        sim.ApplyKnockback(target, caster, moveDir, 140f, 0.18f, height: 24f, isDirect: true, source: strikeAbility);
                    if (qIdx >= 0)
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, qIdx, position: target.Position, secondaryId: HeiQ.CuePropImpact);
                    sim.NotifyMapPropUnitImpact(prop.Id, target, prop.Position, moveDir);
                    if (!sim.IsMapPropIntact(prop.Id))
                        break;
                }
            }
        }

        void ExecuteTowSpinThrow(Simulation sim, Unit caster)
        {
            if (!IsTowing || sim == null || caster == null)
            {
                ClearTowSpinFields();
                return;
            }

            int victimId = TowTargetId;
            int propId = TowPropId;
            float lastTowZ = TowZ;
            bool fromGround = TowSpinFromGround;
            bool spinHitWall = TowSpinHitWall;
            Vector2 aimDir = TowSpinAimDir.LengthSquared() > 1e-4f
                ? Vector2.Normalize(TowSpinAimDir)
                : Simulation.SafeForward(caster);
            Vector2 aimPoint = TowSpinAimPoint;
            byte savedZone = TowStartZone;
            ushort savedComp = TowStartComponent;

            ClearTowFields();
            ClearTowSpinFields();
            if (State == HeiGrappleState.GroundSpin)
            {
                State = HeiGrappleState.Idle;
                CurZ = GroundAt(sim, caster.Position);
                VelXY = Vector2.Zero;
                VelZ = 0f;
            }

            var q = HeiQ.Of(caster);
            var recast = q?.Recast;
            q?.ClearTether(sim, caster);

            if (victimId >= 0)
            {
                var victim = sim.GetUnit(victimId);
                if (victim != null && HeiWireTetherModifier.Of(victim, caster) is HeiWireTetherModifier tether)
                    tether.IsTowed = false;

                if (victim == null || !victim.IsAlive) return;

                // aimPoint was already resolved to a valid walkable landing / building-wall stop in StartTowSpinThrow,
                // so launch straight to aimPoint so the enemy ALWAYS lands dead-center inside the ground target circle!
                Vector2 dest = sim.Nav != null && sim.Nav.IsLoaded
                    ? SettleLandingPoint(sim, sim.Nav, aimPoint, victim.Position, savedZone, savedComp)
                    : aimPoint;
                float throwDist = 24f;
                if (Simulation.TryDirection(victim.Position, dest, out var liveDir, out double liveDist) && liveDist > 8.0)
                {
                    aimDir = liveDir;
                    throwDist = Math.Clamp((float)liveDist, 8f, TowThrowMaxRange + 650f);
                }
                else
                {
                    dest = victim.Position;
                    throwDist = 8f;
                }

                int idx = caster.abilities.IndexOf(this);
                Simulation.Face(caster, aimDir, instant: true);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueTowThrow);

                if (!sim.CanAffect(caster, victim, isDirect: true)) return;

                int baseLevel = recast?.CombatLevel ?? 0;
                int clampDelta = 0;
                int level = baseLevel > 0 ? Simulation.BoostCombatLevel(caster, baseLevel, out clampDelta) : 0;
                float rawDmg = caster.Agility * (fromGround ? (recast?.PullDamageAgiMult ?? 0.42f) : TowUnitThrowAgiMult) * HeiQ.EffectiveQDamageScale(caster);
                float estDmg = sim.EstimateHitDamage(caster, victim, rawDmg, magical: true);
                Ability strikeAbility = (Ability)recast ?? this;
                using (sim.Acting(caster, strikeAbility))
                {
                    var def = sim.ResolveDefense(victim, level, aimDir, caster.Position,
                        canParry: false, out _, isProjectile: false, blockedDamage: estDmg,
                        attackerAbility: strikeAbility, attacker: caster, attackLevelClampDelta: clampDelta, isUnitTargeted: true);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

                    float preHp = victim.Health;
                    float dealt = 0f;
                    int prevStrikeLevel = strikeLevel;
                    strikeLevel = level;
                    try
                    {
                        if (sim.IsAuthority && rawDmg > 0f)
                        {
                            var prevSource = sim.activeDamageSource;
                            sim.activeDamageSource = DamageSourceKind.Ability;
                            try { dealt = sim.ApplyMagicalDamage(caster, victim, rawDmg, isDirect: true); }
                            finally { sim.activeDamageSource = prevSource; }
                        }
                        if (sim.WasHitCountered(caster, victim, dealt)) return;
                        if (!sim.CanDisplaceAfterHit(caster, victim, preHp, estDmg)) return;

                        float ground = GroundAt(sim, victim.Position);
                        float aboveGround = MathF.Max(0f, lastTowZ - ground);
                        float throwDur = Math.Clamp(throwDist / TowUnitThrowSpeed, 0.22f, 0.65f);
                        sim.ApplyKnockback(victim, caster, aimDir, throwDist, throwDur,
                            height: 0f, isDirect: true, source: strikeAbility, passThroughTerrain: true);
                        if (victim.Knockback != null)
                        {
                            ThrownUnitId = victim.Id;
                            ThrownDir = aimDir;
                            ThrownExpectedEnd = dest;
                            ThrownRemaining = throwDur + 0.14f;
                            ThrownStartHeight = Math.Clamp(aboveGround, 0f, 2500f);
                            ThrownHitMask = 0UL;
                            MarkThrownHit(sim, victim);
                            ThrownHitWall = spinHitWall;
                            ThrownFromGround = fromGround;
                        }
                    }
                    finally { strikeLevel = prevStrikeLevel; }
                }
                return;
            }

            if (propId >= 0 && recast != null && q != null)
            {
                var dp = sim.TakeMapPropForLaunch(propId, out _);
                if (dp == null) return;
                float aboveGround = MathF.Max(0f, lastTowZ - GroundAt(sim, dp.Position));
                dp.PeakHeight = Math.Clamp(aboveGround, 0f, 2500f);

                Vector2 launchPos = dp.Position;
                Vector2 dest = aimPoint;
                float travel = 40f;
                if (Simulation.TryDirection(launchPos, dest, out var exactDir, out double exactDist) && exactDist > 8.0)
                {
                    aimDir = exactDir;
                    travel = Math.Clamp((float)exactDist, 20f, TowThrowMaxRange + 650f);
                }

                ThrownDir = aimDir;
                Simulation.Face(caster, aimDir, instant: true);
                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: launchPos, secondaryId: CueTowThrow);

                float hitRadius = Math.Clamp(dp.Radius * 0.96f, 64f, 122f);
                int level = recast.EffectiveCombatLevel(caster);
                float duration = travel / TowPropThrowSpeed + 0.18f;

                // Air-thrown props already resolved tall building walls in StartTowSpinThrow — fly cleanly to dest!
                var pp = ProjectileParams.Linear(hitRadius, level, destroyOnHit: false, dieWithSource: false);
                pp.StopOnTerrain = false;
                var proj = sim.LaunchProjectile(caster, recast, aimDir, TowPropThrowSpeed, travel, duration, pp, origin: launchPos);
                if (proj != null)
                {
                    proj.MapPropId = propId;
                    proj.Variant = fromGround ? HeiQRecast.VariantGroundThrow : HeiQRecast.VariantAirThrow;
                }
                else
                {
                    sim.LandMapProp(propId, dp.Position, dp.YawRad);
                }

                sim.ElectrifyMapProp(propId, caster, q.PropElectrifyDuration, q.PropShockRange,
                    q.RawPropShockDamage(caster), q.PropShockStun,
                    shockSlowPercent: q.PropShockSlowPercent, shockSlowDuration: q.PropShockSlowDuration);
            }
        }

        void StepThrownUnit(Simulation sim, Unit caster, float dt)
        {
            if (ThrownUnitId < 0 || sim == null || caster == null) return;
            var victim = sim.GetUnit(ThrownUnitId);
            if (victim == null || !victim.IsAlive)
            {
                ClearThrownFields();
                return;
            }

            ThrownRemaining -= dt;
            var recast = HeiQ.Of(caster)?.Recast;
            Ability strikeAbility = (Ability)recast ?? this;
            int level = recast != null ? recast.EffectiveCombatLevel(caster) : 0;
            int idx = caster.abilities.IndexOf(this);

            // Bowling collision against other enemies along the thrown hero's flight path.
            if (victim.Knockback != null && sim.IsAuthority)
            {
                float r2 = TowUnitBowlingRadius * TowUnitBowlingRadius;
                var units = sim.Units;
                using (sim.Acting(caster, strikeAbility))
                {
                    for (int i = 0; i < units.Count; i++)
                    {
                        var other = units[i];
                        if (other == null || other == victim || !other.IsAlive || !other.IsTargetable
                            || other.Kind == UnitKind.Ward)
                            continue;
                        if (other.Id >= 0 && other.Id < 64 && (ThrownHitMask & (1UL << other.Id)) != 0UL)
                            continue;
                        if (Vector2.DistanceSquared(victim.Position, other.Position) > r2)
                            continue;
                        if (!sim.CanHitEnemy(caster, other, isDirect: true))
                            continue;

                        MarkThrownHit(sim, other);

                        float rawDmg = caster.Agility * TowUnitBowlingAgiMult;
                        var prevSource = sim.activeDamageSource;
                        int prevStrikeLevel = strikeLevel;
                        sim.activeDamageSource = DamageSourceKind.Ability;
                        strikeLevel = level;
                        float dealt;
                        try { dealt = sim.ApplyMagicalDamage(caster, other, rawDmg, isDirect: true); }
                        finally { sim.activeDamageSource = prevSource; strikeLevel = prevStrikeLevel; }

                        if (!sim.WasHitCountered(caster, other, dealt) && other.IsAlive && other.IsTargetable)
                        {
                            sim.ApplyModifier<StunModifier>(other, caster, TowUnitBowlingStun, isDirect: true);
                            var pushDir = Simulation.SafeDirection(victim.Position, other.Position, ThrownDir, out _);
                            sim.ApplyKnockback(other, caster, pushDir, 180f, 0.18f, height: 28f, isDirect: true, source: strikeAbility);
                        }
                        if (idx >= 0)
                            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: other.Position, secondaryId: CueTowThrowImpact);
                    }
                }
            }

            // Detect touchdown or intentional building wall-slam when the airborne throw finishes.
            if (victim.Knockback == null || ThrownRemaining <= 0f)
            {
                if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(victim.Position.X, victim.Position.Y))
                {
                    byte zone = ResolveZone(sim, victim.Position);
                    victim.Position = sim.FindClearSpace(victim, sim.Nav.SettleDashPosition(victim.Position, victim.Position, zone, StartComponent));
                }
                bool slammedWall = ThrownHitWall || IsWallOrObstacleAhead(sim, victim.Position, ThrownDir);

                if (sim.IsAuthority && victim.IsAlive && victim.IsTargetable && sim.CanAffect(caster, victim, isDirect: true))
                {
                    using (sim.Acting(caster, strikeAbility))
                    {
                        if (slammedWall)
                        {
                            float wallDmg = caster.Agility * EffectiveTowWallSlamBonusAgiMult(caster);
                            var prevSource = sim.activeDamageSource;
                            int prevStrikeLevel = strikeLevel;
                            sim.activeDamageSource = DamageSourceKind.Ability;
                            strikeLevel = level;
                            float dealt;
                            try { dealt = sim.ApplyMagicalDamage(caster, victim, wallDmg, isDirect: true); }
                            finally { sim.activeDamageSource = prevSource; strikeLevel = prevStrikeLevel; }
                            if (!sim.WasHitCountered(caster, victim, dealt) && victim.IsAlive)
                                sim.ApplyModifier<StunModifier>(victim, caster, TowUnitWallStun, isDirect: true);
                        }
                        else
                        {
                            sim.ApplyModifier<StunModifier>(victim, caster, TowUnitLandStun, isDirect: true);
                        }
                    }
                }

                // Landing impact AoE around touchdown point so throwing an enemy onto other enemies always pays off cleanly.
                if (sim.IsAuthority)
                {
                    float impactR2 = TowThrowImpactRadius * TowThrowImpactRadius;
                    var units = sim.Units;
                    using (sim.Acting(caster, strikeAbility))
                    {
                        for (int i = 0; i < units.Count; i++)
                        {
                            var other = units[i];
                            if (other == null || other == victim || !other.IsAlive || !other.IsTargetable
                                || other.Kind == UnitKind.Ward)
                                continue;
                            if (other.Id >= 0 && other.Id < 64 && (ThrownHitMask & (1UL << other.Id)) != 0UL)
                                continue;
                            if (Vector2.DistanceSquared(victim.Position, other.Position) > impactR2)
                                continue;
                            if (!sim.CanHitEnemy(caster, other, isDirect: false))
                                continue;
                            MarkThrownHit(sim, other);

                            float splashDmg = caster.Agility * TowUnitBowlingAgiMult;
                            var prevSource = sim.activeDamageSource;
                            int prevStrikeLevel = strikeLevel;
                            sim.activeDamageSource = DamageSourceKind.Ability;
                            strikeLevel = level;
                            float dealt;
                            try { dealt = sim.ApplyMagicalDamage(caster, other, splashDmg, isDirect: false); }
                            finally { sim.activeDamageSource = prevSource; strikeLevel = prevStrikeLevel; }
                            if (!sim.WasHitCountered(caster, other, dealt) && other.IsAlive && other.IsTargetable)
                            {
                                sim.ApplyModifier<StunModifier>(other, caster, TowUnitBowlingStun, isDirect: false);
                                var pushDir = Simulation.SafeDirection(victim.Position, other.Position, ThrownDir, out _);
                                sim.ApplyKnockback(other, caster, pushDir, 160f, 0.18f, height: 26f, isDirect: false, source: strikeAbility);
                            }
                        }
                    }
                }

                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueTowThrowImpact);

                ClearThrownFields();
            }
        }
    }
}
