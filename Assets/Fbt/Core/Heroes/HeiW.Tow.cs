using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class HeiW
    {
        public const int CueTowStart = 6;
        public const int CueTowRelease = 7;
        public const int CueTowSpinStart = 12;
        public const int CueTowThrow = 13;
        public const int CueTowThrowImpact = 14;

        public const float TowThrowMaxRange = 1050f;
        public const float TowThrowDisplayRange = TowThrowMaxRange;
        public const float TowThrowImpactRadius = 180f;

        const float TowMinLength = 320f;
        const float TowReelSpeed = 1250f;
        const float TowMaxPullSpeed = 2600f;
        const float TowMinRemaining = 1.65f;

        const float TowSpinDurationConst = 0.58f;
        const float TowSpinTargetRadius = 245f;
        const float TowSpinReleaseRadius = 268f;
        const float TowUnitMinThrowDistance = 90f;
        const float TowUnitThrowSpeed = 1850f;
        public const float TowUnitThrowAgiMult = 0.64f;
        public const float TowUnitWallBonusAgiMult = 1.65f;
        public const float TowUnitWallStun = 0.75f;
        public const float TowUnitLandStun = 0.25f;
        public const float TowUnitBowlingAgiMult = 0.72f;
        const float TowUnitBowlingStun = 0.45f;
        const float TowUnitBowlingRadius = 135f;
        const float TowPropThrowSpeed = 1750f;
        const float TowPropMinThrowDistance = 90f;

        public int TowTargetId { get; internal set; } = -1;
        public int TowPropId { get; internal set; } = -1;
        public float TowLength { get; internal set; }
        public float TowZ { get; internal set; }
        public Vector2 TowVelXY { get; internal set; }
        internal byte TowStartZone;
        internal ushort TowStartComponent;

        // Q2 spin-throw state (whirls the tethered enemy or prop around Hei — both on ground after reel-in and in mid-air W).
        public bool TowSpinActive { get; internal set; }
        public float TowSpinElapsed { get; internal set; }
        public float TowSpinDuration { get; internal set; }
        public float TowSpinStartAngle { get; internal set; }
        public float TowSpinTotalArc { get; internal set; }
        public float TowSpinStartRadius { get; internal set; }
        public float TowSpinAngle { get; internal set; }
        public sbyte TowSpinSign { get; internal set; }
        public Vector2 TowSpinAimDir { get; internal set; }
        public Vector2 TowSpinAimPoint { get; internal set; }
        public float TowSpinReelElapsed { get; internal set; }
        public float TowSpinReelDuration { get; internal set; }
        public Vector2 TowSpinReelStartPos { get; internal set; }
        public bool TowSpinFromGround { get; internal set; }
        public bool TowSpinHitWall { get; internal set; }
        public bool TowSpinReelActive => TowSpinActive && TowSpinReelDuration > 1e-4f && TowSpinReelElapsed < TowSpinReelDuration - 1e-4f;

        // Post-throw tracking for wall-slam & enemy-bowling impacts on a flung enemy hero.
        public int ThrownUnitId { get; internal set; } = -1;
        public Vector2 ThrownDir { get; internal set; }
        public Vector2 ThrownExpectedEnd { get; internal set; }
        public float ThrownRemaining { get; internal set; }
        public float ThrownStartHeight { get; internal set; }
        public ulong ThrownHitMask { get; internal set; }
        public bool ThrownHitWall { get; internal set; }
        public bool ThrownFromGround { get; internal set; }

        public bool IsTowing => TowTargetId >= 0 || TowPropId >= 0;

        internal void TryStartTow(Simulation sim, Unit caster)
        {
            if (IsTowing || IsAirComboActive || sim == null || caster == null || !caster.IsAlive) return;
            var q = HeiQ.Of(caster);
            if (q == null || !q.HasActiveTether) return;

            if (q.HasActiveUnitTether)
            {
                var victim = q.GetTetheredTarget(sim, caster);
                if (victim == null || !victim.IsAlive || victim.Kind == UnitKind.Ward || victim.Id == AnchorUnitId) return;
                var tether = HeiWireTetherModifier.Of(victim, caster);
                int towLevel = q.EffectiveCombatLevel(caster);
                if (!sim.CanHitEnemy(caster, victim, isDirect: true)
                    || !Simulation.CanGrabEnemy(sim, caster, victim, towLevel)
                    || (tether != null && sim.IsStunBlocked(victim, caster, tether)))
                    return;
                if (sim.IsAuthority)
                {
                    int prevStrikeLevel = strikeLevel;
                    strikeLevel = towLevel;
                    try
                    {
                        if (sim.IsSkillControlIntercepted(caster, victim, this))
                            return;
                    }
                    finally { strikeLevel = prevStrikeLevel; }
                }

                TowTargetId = victim.Id;
                TowPropId = -1;
                float dist = Vector2.Distance(caster.Position, victim.Position);
                TowLength = MathF.Max(TowMinLength, dist);
                TowZ = GroundAt(sim, victim.Position) + sim.UnitHeight(victim);
                TowVelXY = Vector2.Zero;
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    sim.Nav.ResolveZoneAndComponent(victim.Position, out TowStartZone, out TowStartComponent);
                else { TowStartZone = 0; TowStartComponent = 0; }

                if (sim.IsAuthority)
                {
                    for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                    {
                        if (victim.modifiers[i] is HeiWebTrapModifier webTrap)
                        {
                            victim.modifiers.RemoveAt(i);
                            HeiF.Of(webTrap.Caster)?.AbortWeaveIfTargeting(sim, victim.Id);
                        }
                    }
                    sim.DisplaceUnit(victim, source: this);
                    victim.MoveTarget = null;
                    victim.AttackWardId = -1;
                    victim.AttackSwingRemaining = 0f;
                    victim.Knockback = null;
                    if (tether != null)
                    {
                        tether.IsTowed = true;
                        tether.Remaining = MathF.Max(tether.Remaining, TowMinRemaining);
                        sim.NotifyUnitStunned(victim, caster, tether);
                    }
                }
                q.RecastRemaining = MathF.Max(q.RecastRemaining, TowMinRemaining);

                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueTowStart);
                return;
            }

            if (q.HasActivePropTether)
            {
                int propId = q.TetheredPropId;
                if (!sim.TryGetMapPropInfo(propId, out var kind, out var propPos, out _, out _)
                    || !MapPropDef.IsPullableKind(kind))
                    return;

                var dp = sim.BeginPropCarry(propId, caster);
                if (dp == null) return;

                TowPropId = propId;
                TowTargetId = -1;
                TowLength = MathF.Max(TowMinLength, Vector2.Distance(caster.Position, propPos));
                TowZ = GroundAt(sim, propPos) + dp.CurrentHeight;
                TowVelXY = Vector2.Zero;
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    sim.Nav.ResolveZoneAndComponent(propPos, out TowStartZone, out TowStartComponent);
                else { TowStartZone = 0; TowStartComponent = 0; }
                q.RecastRemaining = MathF.Max(q.RecastRemaining, TowMinRemaining);

                int idx = caster.abilities.IndexOf(this);
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: propPos, secondaryId: CueTowStart);
            }
        }

        internal Vector2 PreviewAirThrowPoint(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            if (caster == null) return aimPoint;
            Vector2 clamped = ClampTowThrowPoint(caster, aimPoint);
            bool grounded = !IsAirborne || isGroundPull;
            return ResolveAirThrowDestination(sim, caster.Position, clamped, TowStartZone, TowStartComponent,
                settleWalkable: true, out _, stopOnAnyObstacle: grounded);
        }

        internal static Vector2 ClampTowThrowPoint(Unit caster, Vector2 aimPoint)
        {
            if (caster == null) return aimPoint;
            Vector2 fallback = Simulation.SafeForward(caster);
            Vector2 dir = Simulation.SafeDirection(caster.Position, aimPoint, fallback, out double dist);
            if (dist < TowUnitMinThrowDistance)
                return caster.Position + dir * 180f;
            if (dist > TowThrowMaxRange)
                return caster.Position + dir * TowThrowMaxRange;
            return aimPoint;
        }

        void StepTow(Simulation sim, Unit caster, float subDt)
        {
            if (!IsTowing || sim == null || caster == null || !caster.IsAlive || subDt <= 1e-6f)
                return;

            var q = HeiQ.Of(caster);
            if (TowTargetId >= 0)
            {
                var victim = sim.GetUnit(TowTargetId);
                bool victimOk = victim != null && victim.IsAlive && victim.IsTargetable
                    && !victim.IsAnchored && sim.CanHitEnemy(caster, victim, isDirect: true);
                bool tetherGone = (sim.IsAuthority && victim != null && HeiWireTetherModifier.Of(victim, caster) == null)
                    || q == null || q.TetheredTargetId != (victim?.Id ?? -1);
                if (!victimOk || tetherGone)
                {
                    ReleaseTow(sim, caster, launchBallistic: victimOk && tetherGone);
                    return;
                }

                if (TowSpinActive)
                {
                    if (sim.IsAuthority && HeiWireTetherModifier.Of(victim, caster) is HeiWireTetherModifier activeTether)
                        activeTether.Remaining = MathF.Max(activeTether.Remaining, 0.35f);
                    q.RecastRemaining = MathF.Max(q.RecastRemaining, 0.35f);
                    StepTowSpin(sim, caster, victim, null, subDt);
                    return;
                }
                StepTowFollowUnit(sim, caster, victim, subDt);
                return;
            }

            if (TowPropId >= 0)
            {
                var dp = sim.FindDynamicProp(TowPropId);
                bool propOk = dp != null && dp.State == DynamicPropState.Airborne;
                bool tetherGone = q == null || q.TetheredPropId != TowPropId;
                if (!propOk || tetherGone)
                {
                    ReleaseTow(sim, caster, launchBallistic: propOk && tetherGone);
                    return;
                }
                if (!sim.IsPropElectrified(TowPropId))
                    sim.ElectrifyMapProp(TowPropId, caster, q.PropElectrifyDuration, q.PropShockRange,
                        q.RawPropShockDamage(caster), q.PropShockStun,
                        shockSlowPercent: q.PropShockSlowPercent, shockSlowDuration: q.PropShockSlowDuration);

                if (TowSpinActive)
                {
                    q.RecastRemaining = MathF.Max(q.RecastRemaining, 0.35f);
                    StepTowSpin(sim, caster, null, dp, subDt);
                    return;
                }
                StepTowFollowProp(sim, caster, dp, subDt);
            }
        }

        void StepTowFollowUnit(Simulation sim, Unit caster, Unit victim, float subDt)
        {
            TowLength = MathF.Max(TowMinLength, TowLength - TowReelSpeed * subDt);

            Vector2 prevPos = victim.Position;
            Vector2 fromHei = prevPos - caster.Position;
            float dist = fromHei.Length();
            Vector2 nextPos = prevPos;

            if (dist > TowLength && dist > 1e-3f)
            {
                Vector2 desired = caster.Position + (fromHei / dist) * TowLength;
                Vector2 delta = desired - prevPos;
                float maxStep = TowMaxPullSpeed * subDt;
                float dLen = delta.Length();
                if (dLen > maxStep && dLen > 1e-4f)
                    delta = delta * (maxStep / dLen);
                nextPos = ClampInsideZone(sim, prevPos, prevPos + delta);
            }
            else if (VelXY.LengthSquared() > 200f * 200f)
            {
                Vector2 velDir = Vector2.Normalize(VelXY);
                float ahead = Vector2.Dot(fromHei, velDir);
                if (ahead < -TowMinLength * 0.35f)
                {
                    Vector2 behind = caster.Position - velDir * TowMinLength;
                    Vector2 delta = (behind - prevPos) * MathF.Min(1f, 8.0f * subDt);
                    float maxStep = TowMaxPullSpeed * 0.75f * subDt;
                    float dLen = delta.Length();
                    if (dLen > maxStep && dLen > 1e-4f)
                        delta = delta * (maxStep / dLen);
                    nextPos = ClampInsideZone(sim, prevPos, prevPos + delta);
                }
            }

            victim.Position = nextPos;
            victim.MoveTarget = null;
            victim.Knockback = null;

            Vector2 instVel = (nextPos - prevPos) / subDt;
            TowVelXY = Vector2.Lerp(TowVelXY, instVel, 1f - MathF.Exp(-14f * subDt));

            if (Simulation.TryDirection(nextPos, caster.Position, out var toHei, out _))
                Simulation.Face(victim, toHei, instant: false);

            float victimGround = GroundAt(sim, nextPos);
            float heiAbove = MathF.Max(0f, CurZ - GroundAt(sim, caster.Position));
            float targetZ = heiAbove > 18f
                ? MathF.Max(victimGround, victimGround + heiAbove * 0.78f)
                : victimGround;
            float zRate = targetZ < TowZ ? 18f : 10f;
            float zLerp = 1f - MathF.Exp(-zRate * subDt);
            TowZ = MathF.Max(victimGround, TowZ + (targetZ - TowZ) * zLerp);
        }

        void StepTowFollowProp(Simulation sim, Unit caster, DynamicMapProp dp, float subDt)
        {
            TowLength = MathF.Max(TowMinLength, TowLength - TowReelSpeed * subDt);

            Vector2 prevPos = dp.Position;
            Vector2 fromHei = prevPos - caster.Position;
            float dist = fromHei.Length();
            Vector2 nextPos = prevPos;

            if (dist > TowLength && dist > 1e-3f)
            {
                Vector2 desired = caster.Position + (fromHei / dist) * TowLength;
                Vector2 delta = desired - prevPos;
                float maxStep = TowMaxPullSpeed * subDt;
                float dLen = delta.Length();
                if (dLen > maxStep && dLen > 1e-4f)
                    delta = delta * (maxStep / dLen);
                nextPos = ClampInsideZone(sim, prevPos, prevPos + delta);
            }
            else if (VelXY.LengthSquared() > 200f * 200f)
            {
                Vector2 velDir = Vector2.Normalize(VelXY);
                float ahead = Vector2.Dot(fromHei, velDir);
                if (ahead < -TowMinLength * 0.35f)
                {
                    Vector2 behind = caster.Position - velDir * TowMinLength;
                    Vector2 delta = (behind - prevPos) * MathF.Min(1f, 8.0f * subDt);
                    float maxStep = TowMaxPullSpeed * 0.75f * subDt;
                    float dLen = delta.Length();
                    if (dLen > maxStep && dLen > 1e-4f)
                        delta = delta * (maxStep / dLen);
                    nextPos = ClampInsideZone(sim, prevPos, prevPos + delta);
                }
            }

            Vector2 instVel = (nextPos - prevPos) / subDt;
            TowVelXY = Vector2.Lerp(TowVelXY, instVel, 1f - MathF.Exp(-14f * subDt));

            float propGround = GroundAt(sim, nextPos);
            float heiAbove = MathF.Max(0f, CurZ - GroundAt(sim, caster.Position));
            float targetZ = heiAbove > 18f
                ? MathF.Max(propGround, propGround + heiAbove * 0.78f)
                : propGround;
            float zRate = targetZ < TowZ ? 18f : 10f;
            TowZ = MathF.Max(propGround, TowZ + (targetZ - TowZ) * (1f - MathF.Exp(-zRate * subDt)));

            float nextYaw = dp.YawRad + (TowVelXY.Length() > 160f ? 2.4f * subDt : 0.6f * subDt);
            sim.UpdateCarriedProp(dp.Id, nextPos, MathF.Max(0f, TowZ - propGround), nextYaw);
        }

        internal void ReleaseTow(Simulation sim, Unit caster, bool launchBallistic, bool clearQTether = true)
        {
            if (!IsTowing) return;
            if (TowSpinActive && launchBallistic)
            {
                ExecuteTowSpinThrow(sim, caster);
                return;
            }

            int victimId = TowTargetId;
            int propId = TowPropId;
            float lastTowZ = TowZ;
            Vector2 carryVel = TowVelXY.LengthSquared() > 120f * 120f ? TowVelXY : VelXY * 0.75f;
            byte savedZone = TowStartZone;
            ushort savedComp = TowStartComponent;

            ClearTowFields();
            ClearTowSpinFields();

            if (victimId >= 0)
            {
                var q = caster != null ? HeiQ.Of(caster) : null;
                var victim = sim?.GetUnit(victimId);
                var tether = victim != null ? HeiWireTetherModifier.Of(victim, caster) : null;
                if (tether != null)
                    tether.IsTowed = false;

                if (clearQTether)
                {
                    if (q != null && q.TetheredTargetId == victimId)
                        q.ClearTether(sim, caster);
                }
                else if (q != null && q.TetheredTargetId == victimId && victim != null && victim.IsAlive)
                {
                    if (q.RecastRemaining < 1.0f)
                        q.RecastRemaining = 1.0f;
                    if (tether != null)
                    {
                        tether.HasLastPositions = false;
                        tether.LeashRadius = Math.Clamp(Vector2.Distance(caster.Position, victim.Position), q.MinLeashRadius, q.TetherBreakRange);
                        tether.Remaining = MathF.Max(tether.Remaining, 1.0f);
                    }
                }

                if (sim == null || victim == null || !victim.IsAlive) return;

                int idx = caster != null ? caster.abilities.IndexOf(this) : -1;
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: victim.Position, secondaryId: CueTowRelease);

                float ground = GroundAt(sim, victim.Position);
                float aboveGround = MathF.Max(0f, lastTowZ - ground);
                float carrySpeed = carryVel.Length();

                bool launched = false;
                if (launchBallistic && sim.IsAuthority && caster != null && !victim.IsAnchored
                    && sim.CanAffect(caster, victim, isDirect: true)
                    && (carrySpeed > 180f || aboveGround > 20f))
                {
                    Vector2 carryDir = carrySpeed > 1e-3f
                        ? carryVel / carrySpeed
                        : Simulation.SafeDirection(victim.Position, caster.Position, Simulation.SafeForward(caster), out _);
                    float carryDist = Math.Clamp(carrySpeed * 0.24f, 65f, 340f);
                    float carryDur = Math.Clamp(carryDist / MathF.Max(680f, carrySpeed), 0.18f, 0.36f);
                    float arcHeight = Math.Clamp(MathF.Max(36f, aboveGround), 36f, 260f);
                    sim.ApplyKnockback(victim, caster, carryDir, carryDist, carryDur,
                        height: arcHeight, isDirect: true, source: this, passThroughTerrain: true);
                    launched = victim.Knockback != null;
                }

                if (!launched && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(victim.Position.X, victim.Position.Y))
                {
                    byte zone = savedZone != MapNavGrid.ZoneOutside ? savedZone : ResolveZone(sim, victim.Position);
                    victim.Position = sim.FindClearSpace(victim, sim.Nav.SettleDashPosition(victim.Position, victim.Position, zone, savedComp));
                }
                return;
            }

            if (propId >= 0)
            {
                var q = caster != null ? HeiQ.Of(caster) : null;
                bool keepPropTether = !clearQTether && q != null && q.TetheredPropId == propId;
                if (clearQTether && q != null && q.TetheredPropId == propId)
                    q.ClearTether(sim, caster);

                if (sim == null) return;
                var dp = sim.FindDynamicProp(propId);
                if (dp == null || dp.State == DynamicPropState.Broken) return;

                int idx = caster != null ? caster.abilities.IndexOf(this) : -1;
                if (idx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: dp.Position, secondaryId: CueTowRelease);

                float carrySpeed = carryVel.Length();
                if (!keepPropTether && launchBallistic && carrySpeed > 260f && caster != null && q?.Recast != null)
                {
                    var launchedDp = sim.TakeMapPropForLaunch(propId, out _);
                    if (launchedDp != null)
                    {
                        float dropAbove = MathF.Max(0f, lastTowZ - GroundAt(sim, launchedDp.Position));
                        launchedDp.PeakHeight = Math.Clamp(dropAbove, 0f, 2500f);
                        Vector2 carryDir = carryVel / carrySpeed;
                        Vector2 launchPos = ResolveTowPropLaunchOrigin(sim, launchedDp.Position, carryDir);
                        float travel = Math.Clamp(carrySpeed * 0.28f, 120f, 360f);
                        float speed = Math.Clamp(carrySpeed * 1.25f, 950f, 2200f);
                        float hitRadius = Math.Clamp(launchedDp.Radius * 0.92f, 58f, 115f);
                        var pp = ProjectileParams.Linear(hitRadius, q.Recast.EffectiveCombatLevel(caster), destroyOnHit: false, dieWithSource: false);
                        pp.StopOnTerrain = true;
                        var proj = sim.LaunchProjectile(caster, q.Recast, carryDir, speed, travel, travel / speed + 0.15f, pp, origin: launchPos);
                        if (proj != null)
                        {
                            proj.MapPropId = propId;
                            if (dropAbove > 10f)
                                proj.Variant = HeiQRecast.VariantAirThrow;
                            return;
                        }
                    }
                }

                Vector2 landPos = dp.Position;
                if (keepPropTether && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(landPos.X, landPos.Y))
                    landPos = SettleLandingPoint(sim, sim.Nav, landPos, caster != null ? caster.Position : landPos, savedZone, savedComp);
                sim.LandMapProp(propId, landPos, dp.YawRad);
                if (keepPropTether && q.RecastRemaining < 1.0f)
                    q.RecastRemaining = 1.0f;
                if (caster != null && q != null)
                    sim.ElectrifyMapProp(propId, caster, q.PropElectrifyDuration, q.PropShockRange,
                        q.RawPropShockDamage(caster), q.PropShockStun,
                        shockSlowPercent: q.PropShockSlowPercent, shockSlowDuration: q.PropShockSlowDuration);
            }
        }

        static bool IsTallBuildingWallCell(MapNavGrid nav, Vector2 pt)
        {
            if (nav == null || !nav.IsLoaded) return false;
            int idx = nav.CellIndex(pt.X, pt.Y);
            if (idx < 0) return false;
            byte fl = nav.Flags[idx];
            return (fl & MapNavGrid.NavSightBlocked) != 0 && (fl & MapNavGrid.NavTree) == 0;
        }

        static bool IsObstacleCell(MapNavGrid nav, Vector2 pt) =>
            nav != null && nav.IsLoaded && !nav.IsWalkablePoint(pt.X, pt.Y);

        static bool IsSolidPropObstacle(Simulation sim, Vector2 pt, float pad = 42f)
        {
            if (sim == null) return false;
            var dynProps = sim.DynamicProps;
            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (dp.State != DynamicPropState.Resting) continue;
                if (dp.Kind == MapPropKind.Manhole || dp.Kind == MapPropKind.Cone) continue;
                float r = dp.Radius + pad;
                if (Vector2.DistanceSquared(pt, dp.Position) <= r * r) return true;
            }
            var nav = sim.Nav;
            if (nav != null && nav.IsLoaded && nav.PropCount > 0)
            {
                bool allowClutter = sim.HasInteractivePropBatter();
                var props = nav.Props;
                foreach (int i in nav.QueryPropsInRadius(pt, pad))
                {
                    var pr = props[i];
                    if (pr.Kind == MapPropKind.Manhole || pr.Kind == MapPropKind.Cone) continue;
                    float r = pr.Radius + pad;
                    if (Vector2.DistanceSquared(pt, pr.Position) > r * r) continue;
                    if (MapPropDef.IsProceduralClutterKind(pr.Kind) && !allowClutter) continue;
                    if (sim.FindDynamicProp(pr.Id) != null) continue;
                    return true;
                }
            }
            return false;
        }

        static bool IsWallOrObstacleAhead(Simulation sim, Vector2 pos, Vector2 dir)
        {
            if (sim == null || dir.LengthSquared() < 1e-4f) return false;
            var n = Vector2.Normalize(dir);
            var nav = sim.Nav;
            for (int i = 1; i <= 4; i++)
            {
                Vector2 p = pos + n * (32f * i);
                if (IsObstacleCell(nav, p) || IsSolidPropObstacle(sim, p, 36f))
                    return true;
            }
            return false;
        }

        Vector2 ResolveAirThrowDestination(Simulation sim, Vector2 start, Vector2 aimPoint, byte savedZone, ushort savedComp,
            bool settleWalkable, out bool hitObstacle, bool stopOnAnyObstacle = false)
        {
            hitObstacle = false;
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded)
            {
                if (!stopOnAnyObstacle || sim == null) return aimPoint;
                if (!Simulation.TryDirection(start, aimPoint, out var pDir, out double pDistD) || pDistD <= 12.0)
                    return aimPoint;
                float pDist = (float)pDistD;
                bool seenOpenProp = !IsSolidPropObstacle(sim, start);
                const float pStep = 18f;
                for (float d = pStep; d < pDist; d += pStep)
                {
                    Vector2 pt = start + pDir * d;
                    if (!IsSolidPropObstacle(sim, pt))
                        seenOpenProp = true;
                    else if (seenOpenProp && d >= 36f)
                    {
                        hitObstacle = true;
                        return pt - pDir * pStep;
                    }
                }
                if (IsSolidPropObstacle(sim, aimPoint))
                {
                    hitObstacle = true;
                    return aimPoint - pDir * pStep;
                }
                return aimPoint;
            }

            Vector2 clampedAim = ClampInsideZone(sim, start, aimPoint);
            if (!Simulation.TryDirection(start, clampedAim, out var dir, out double distD) || distD <= 12.0)
                return settleWalkable ? SettleLandingPoint(sim, nav, clampedAim, start, savedZone, savedComp) : clampedAim;

            float dist = (float)distD;
            bool startBlocked = stopOnAnyObstacle
                ? (IsObstacleCell(nav, start) || IsSolidPropObstacle(sim, start))
                : IsTallBuildingWallCell(nav, start);
            bool seenOpenAir = !startBlocked;
            Vector2 lastWalkable = nav.IsWalkablePoint(start.X, start.Y) ? start : clampedAim;
            bool hasLastWalkable = nav.IsWalkablePoint(start.X, start.Y);

            const float step = 18f;
            for (float d = step; d < dist; d += step)
            {
                Vector2 pt = start + dir * d;
                bool wall = stopOnAnyObstacle
                    ? (IsObstacleCell(nav, pt) || IsSolidPropObstacle(sim, pt))
                    : IsTallBuildingWallCell(nav, pt);
                if (!wall)
                {
                    seenOpenAir = true;
                    if (nav.IsWalkablePoint(pt.X, pt.Y))
                    {
                        lastWalkable = pt;
                        hasLastWalkable = true;
                    }
                }
                else if (seenOpenAir && d >= 36f)
                {
                    hitObstacle = true;
                    Vector2 wallStop = hasLastWalkable ? lastWalkable : (pt - dir * 36f);
                    return settleWalkable ? SettleLandingPoint(sim, nav, wallStop, start, savedZone, savedComp) : wallStop;
                }
            }

            bool aimBlocked = stopOnAnyObstacle
                ? (IsObstacleCell(nav, clampedAim) || IsSolidPropObstacle(sim, clampedAim))
                : IsTallBuildingWallCell(nav, clampedAim);
            if (aimBlocked)
            {
                hitObstacle = true;
                Vector2 wallStop = hasLastWalkable ? lastWalkable : (clampedAim - dir * 36f);
                return settleWalkable ? SettleLandingPoint(sim, nav, wallStop, start, savedZone, savedComp) : wallStop;
            }

            return settleWalkable ? SettleLandingPoint(sim, nav, clampedAim, start, savedZone, savedComp) : clampedAim;
        }

        Vector2 SettleLandingPoint(Simulation sim, MapNavGrid nav, Vector2 pt, Vector2 fallback, byte savedZone, ushort savedComp)
        {
            if (nav.IsWalkablePoint(pt.X, pt.Y)) return pt;
            byte zone = savedZone != MapNavGrid.ZoneOutside ? savedZone : ResolveZone(sim, pt);
            return nav.SettleDashPosition(pt, fallback, zone, savedComp);
        }

        static Vector2 ResolveTowPropLaunchOrigin(Simulation sim, Vector2 pos, Vector2 dir)
        {
            var nav = sim?.Nav;
            if (nav == null || !nav.IsLoaded) return pos;
            if (nav.IsDashTraversablePoint(pos.X, pos.Y) && nav.TraceDashSegment(pos, pos + dir * 64f, out _))
                return pos;
            for (float d = 32f; d <= 128f; d += 32f)
            {
                var cand = pos + dir * d;
                if (nav.IsDashTraversablePoint(cand.X, cand.Y) && nav.TraceDashSegment(cand, cand + dir * 64f, out _))
                    return cand;
            }
            return pos;
        }

        void ClearTowFields()
        {
            TowTargetId = -1;
            TowPropId = -1;
            TowLength = 0f;
            TowZ = 0f;
            TowVelXY = default;
            TowStartZone = 0;
            TowStartComponent = 0;
        }

        void ClearTowSpinFields()
        {
            TowSpinActive = false;
            TowSpinElapsed = 0f;
            TowSpinDuration = 0f;
            TowSpinStartAngle = 0f;
            TowSpinTotalArc = 0f;
            TowSpinStartRadius = 0f;
            TowSpinAngle = 0f;
            TowSpinSign = 0;
            TowSpinAimDir = default;
            TowSpinAimPoint = default;
            TowSpinReelElapsed = 0f;
            TowSpinReelDuration = 0f;
            TowSpinReelStartPos = default;
            TowSpinFromGround = false;
            TowSpinHitWall = false;
        }

        void ClearThrownFields()
        {
            ThrownUnitId = -1;
            ThrownDir = default;
            ThrownExpectedEnd = default;
            ThrownRemaining = 0f;
            ThrownStartHeight = 0f;
            ThrownHitMask = 0UL;
            ThrownHitWall = false;
            ThrownFromGround = false;
        }
    }
}
