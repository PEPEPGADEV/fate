using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoQPhase : byte
    {
        None = 0,
        Extending = 1,
        Pulling = 2,
        Retracting = 3,
        PortalTransit = 4,
    }

    /// <summary>
    /// Normal dispellable stun hold applied while Sticky Fingers' detached zipper arm drags a hooked enemy back (Bruno Q).
    /// Respects all interrupt-safety rules: dispellable by basic/strong debuff dispels, never bypasses combos/stun-immunity/
    /// Reaction Charm/equal-or-higher shields, and settles the victim safely on walkable nav if broken mid-pull.
    /// </summary>
    public sealed class BrunoZipperHookModifier : Modifier
    {
        public override bool Stuns => true;
        public override bool BlocksActions => true;
        public override bool DisablesTeleport => true;
        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => debuffs;

        public static BrunoZipperHookModifier Of(Unit unit, Unit caster = null)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.modifiers.Count; i++)
                if (unit.modifiers[i] is BrunoZipperHookModifier m && (caster == null || m.Caster == caster))
                    return m;
            return null;
        }

        internal override void OnDispelled(Simulation sim, Unit target)
        {
            if (sim != null && target != null && target.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(target, sim.SettleOnNav(target.Position))
                    : sim.FindClearSpace(target, target.Position);
                target.Position = settled;
            }
        }
    }

    /// <summary>
    /// Bruno Bucciarati Q — Zipper Arm:
    /// Sticky Fingers appears in front of Bruno, unzips its own forearm, and launches its detached fist forward
    /// on a lengthening golden zipper (LVL 1 linear projectile). On hitting an enemy, the arm rapidly yanks the
    /// victim straight back in front of Sticky Fingers and pops them airborne for 1.0 s.
    /// </summary>
    public sealed class BrunoQ : Ability, IVectorBounceAbility
    {
        public const string Name = "bruno_q";

        public const int CueLaunch = 1;
        public const int CueHookHit = 2;
        public const int CueHookLaunch = 3;
        public const int CueHookRetract = 4;
        public const int CuePortalLaunch = 5;
        public const int CuePortalTransit = 6;

        const float MaxPullDurationSafety = 0.85f;
        const float MaxRetractDurationSafety = 0.85f;

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; set; } = 950f;
        public float ProjectileSpeed { get; set; } = 2100f;
        public float ProjectileRadius { get; set; } = 80f;
        public float PullSpeed { get; set; } = 2600f;
        public float RetractSpeed { get; set; } = 2800f;
        public float ArriveDistance { get; set; } = 135f;
        public float HitDamageMultiplier { get; set; } = 1.15f;
        public float LaunchDamageMultiplier { get; set; } = 0.95f;
        public float KnockupHeight { get; set; } = 310f;
        public float KnockupDistance { get; set; } = 35f;
        public float KnockupDuration { get; set; } = 1.00f;
        public float KnockupStunDuration { get; set; } = 1.05f;
        public float PortalReachRadius { get; set; } = 450f;
        public float PortalAimRadius { get; set; } = 220f;
        public float PortalPullTransitDuration { get; set; } = 0.18f;

        public BrunoQPhase Phase { get; internal set; }
        public int ProjectileId { get; internal set; } = -1;
        public int VictimId { get; internal set; } = -1;
        public Vector2 HookOrigin { get; internal set; }
        public Vector2 HookTip { get; internal set; }
        public Vector2 HookDirection { get; internal set; } = Vector2.UnitX;
        public float PhaseElapsed { get; internal set; }

        public bool ViaPortal { get; internal set; }
        public int EntryPortalId { get; internal set; } = -1;
        public int ExitPortalId { get; internal set; } = -1;
        public Vector2 EntryPortalPos { get; internal set; }
        public Vector2 EntryPortalStandPos { get; internal set; }
        public Vector2 ExitPortalPos { get; internal set; }
        public Vector2 ExitPortalStandPos { get; internal set; }
        public bool EntryPortalIsWall { get; internal set; }
        public bool ExitPortalIsWall { get; internal set; }
        public Vector2 EntryPortalNormal { get; internal set; } = Vector2.UnitX;
        public Vector2 ExitPortalNormal { get; internal set; } = Vector2.UnitX;

        public static BrunoQ Of(Unit unit) => unit?.FindAbility<BrunoQ>();

        public static BrunoQ FromData()
        {
            var raw = HeroData.Ability(Name);
            var values = Kv1.Block(raw, "AbilityValues");
            float F(string key, float def) => Kv1.Float(values, key, def);
            return new BrunoQ
            {
                CombatLevel = Math.Clamp((int)Kv1.Float(raw, "CombatLevel", F("combat_level", 1f)), 0, 5),
                CastTime = F("custom_cast_time", 0.22f),
                Cooldown = F("custom_cooldown", 9.0f),
                CastRange = F("cast_range", 950f),
                ProjectileSpeed = F("projectile_speed", 2100f),
                ProjectileRadius = F("projectile_radius", 80f),
                PullSpeed = F("pull_speed", 2600f),
                RetractSpeed = F("retract_speed", 2800f),
                ArriveDistance = F("arrive_distance", 135f),
                HitDamageMultiplier = F("hit_damage_multiplier", 1.15f),
                LaunchDamageMultiplier = F("launch_damage_multiplier", 0.95f),
                KnockupHeight = F("knockup_height", 310f),
                KnockupDistance = F("knockup_distance", 35f),
                KnockupDuration = F("knockup_duration", 1.00f),
                KnockupStunDuration = F("knockup_stun_duration", 1.05f),
                PortalReachRadius = Math.Max(150f, F("portal_reach_radius", 450f)),
                PortalAimRadius = Math.Max(90f, F("portal_aim_radius", 220f)),
                PortalPullTransitDuration = Math.Clamp(F("portal_pull_transit_duration", 0.18f), 0.05f, 0.50f),
            };
        }

        public float EffectiveCastRange(Unit caster) =>
            CastRange + (BrunoTalents.HasLongZipperArm(caster) ? BrunoTalents.LongZipperQRangeBonus : 0f);

        public float EffectiveProjectileSpeed(Unit caster) =>
            ProjectileSpeed + (BrunoTalents.HasLongZipperArm(caster) ? BrunoTalents.LongZipperQSpeedBonus : 0f);

        public float EffectiveHitDamageMultiplier(Unit caster) =>
            HitDamageMultiplier + (BrunoTalents.HasLongZipperArm(caster) ? BrunoTalents.LongZipperQHitAgiBonus : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override bool AimOnHudClick => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;

        public bool VectorPreviewStartsAtHit => true;

        public bool CanVectorCast(Unit caster) =>
            caster != null && caster.IsAlive && Phase == BrunoQPhase.None && !caster.IsHiddenFromMap
            && TryGetActivePortalStandby(caster, out _, out _);

        public bool TryGetActivePortalStandby(Unit caster, out BrunoZipperPortal entryPortal, out BrunoZipperPortal exitPortal)
        {
            entryPortal = default;
            exitPortal = default;
            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap) return false;
            var d = BrunoD.Of(caster);
            if (d == null || d.PortalCount < 2) return false;
            if (d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;

            float reachSq = PortalReachRadius * PortalReachRadius;
            int count = d.PortalCount;
            int bestEntryIdx = -1;
            int bestExitIdx = -1;
            float bestEntryDistSq = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                var pEntry = d.GetPortal(i);
                float distSq = PortalDistSq(caster.Position, pEntry);
                if (distSq > reachSq || distSq >= bestEntryDistSq) continue;

                int linkedExitIdx = -1;
                for (int j = count - 1; j >= 0; j--)
                {
                    if (j == i) continue;
                    if (d.CanTravelBetween(pEntry.Id, d.GetPortal(j).Id, caster))
                    {
                        linkedExitIdx = j;
                        break;
                    }
                }
                if (linkedExitIdx < 0) continue;

                bestEntryIdx = i;
                bestExitIdx = linkedExitIdx;
                bestEntryDistSq = distSq;
            }

            if (bestEntryIdx < 0) return false;
            entryPortal = d.GetPortal(bestEntryIdx);
            exitPortal = d.GetPortal(bestExitIdx);
            return true;
        }

        public bool TryResolvePortalPair(
            Unit caster,
            Vector2 aimPoint,
            out BrunoZipperPortal entryPortal,
            out BrunoZipperPortal exitPortal,
            float reachRadius = -1f,
            float aimRadius = -1f)
        {
            entryPortal = default;
            exitPortal = default;
            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap) return false;
            var d = BrunoD.Of(caster);
            if (d == null || d.PortalCount < 2) return false;
            if (d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;

            float reach = reachRadius > 0f ? reachRadius : PortalReachRadius;
            float aim = aimRadius > 0f ? aimRadius : PortalAimRadius;
            float reachSq = reach * reach;
            float aimSq = aim * aim;

            int count = d.PortalCount;
            int bestEntryIdx = -1;
            int bestExitIdx = -1;
            float bestAimDistSq = float.PositiveInfinity;
            float bestEntryDistSq = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                var pEntry = d.GetPortal(i);
                float entryDistSq = PortalDistSq(caster.Position, pEntry);
                if (entryDistSq > reachSq) continue;

                for (int j = 0; j < count; j++)
                {
                    if (j == i) continue;
                    var pExit = d.GetPortal(j);
                    if (!d.CanTravelBetween(pEntry.Id, pExit.Id, caster)) continue;
                    float aimDistSq = PortalDistSq(aimPoint, pExit);
                    if (aimDistSq > aimSq) continue;

                    if (bestExitIdx < 0 || aimDistSq < bestAimDistSq - 1e-2f
                        || (MathF.Abs(aimDistSq - bestAimDistSq) <= 1e-2f && entryDistSq < bestEntryDistSq))
                    {
                        bestEntryIdx = i;
                        bestExitIdx = j;
                        bestAimDistSq = aimDistSq;
                        bestEntryDistSq = entryDistSq;
                    }
                }
            }

            if (bestEntryIdx < 0) return false;
            entryPortal = d.GetPortal(bestEntryIdx);
            exitPortal = d.GetPortal(bestExitIdx);
            return true;
        }

        public bool ComputeVectorRoute(
            Simulation sim,
            Unit caster,
            Vector2 aimPoint,
            float? bounceAngle,
            out Vector2 firstHit,
            out Vector2 hitNormal,
            out Vector2 secondEnd)
        {
            firstHit = default;
            hitNormal = Vector2.UnitX;
            secondEnd = default;
            if (!TryResolvePortalPair(caster, aimPoint, out var entryPortal, out var exitPortal))
                return false;

            var dir = ComputePortalFireDirection(entryPortal, exitPortal, aimPoint, bounceAngle);
            firstHit = exitPortal.SurfacePosition;
            hitNormal = exitPortal.IsWall ? Simulation.SafeForwardOr(exitPortal.Normal, dir) : dir;
            var rawEnd = exitPortal.Position + dir * EffectiveCastRange(caster);
            if (sim != null && sim.Nav != null && sim.Nav.IsLoaded
                && !sim.Nav.TraceDashSegment(exitPortal.Position, rawEnd, out var clampedEnd))
                secondEnd = clampedEnd;
            else
                secondEnd = rawEnd;
            return true;
        }

        static float PortalDistSq(Vector2 point, in BrunoZipperPortal portal)
        {
            float dPos = Vector2.DistanceSquared(point, portal.Position);
            float dSurf = Vector2.DistanceSquared(point, portal.SurfacePosition);
            return Math.Min(dPos, dSurf);
        }

        static Vector2 ComputePortalFireDirection(
            in BrunoZipperPortal entryPortal,
            in BrunoZipperPortal exitPortal,
            Vector2 aimPoint,
            float? steerAngle)
        {
            Vector2 dir;
            if (steerAngle.HasValue && float.IsFinite(steerAngle.Value))
            {
                dir = new Vector2(MathF.Cos(steerAngle.Value), MathF.Sin(steerAngle.Value));
            }
            else if (Simulation.TryDirection(exitPortal.Position, aimPoint, out var toAim, out double aimDist) && aimDist >= 18.0)
            {
                dir = toAim;
            }
            else if (exitPortal.IsWall)
            {
                dir = Simulation.SafeForwardOr(exitPortal.Normal, Vector2.UnitX);
            }
            else
            {
                dir = Simulation.SafeDirection(entryPortal.Position, exitPortal.Position, Vector2.UnitX, out _);
            }

            if (exitPortal.IsWall)
            {
                var n = Simulation.SafeForwardOr(exitPortal.Normal, Vector2.UnitX);
                if (Vector2.Dot(dir, n) < 0.12f)
                {
                    var tangent = new Vector2(-n.Y, n.X);
                    float side = Vector2.Dot(dir, tangent) >= 0f ? 1f : -1f;
                    dir = Vector2.Normalize(n * 0.14f + tangent * (side * 0.99f));
                }
            }
            return Simulation.SafeForwardOr(dir, Vector2.UnitX);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (Phase != BrunoQPhase.None) return false;
            var r = BrunoR.Of(caster);
            if (r != null && r.Phase != BrunoRPhase.None) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;
            var w = BrunoW.Of(caster);
            if (w != null && ((w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching) || w.PostRideQLockoutRemaining > 0f))
                return false;
            if (BrunoE.Of(caster)?.IsDashing == true) return false;
            var t = BrunoT.Of(caster);
            if (t != null && t.Phase != BrunoTPhase.None) return false;
            var arr = BrunoTArrivederci.Of(caster);
            if (arr != null && arr.Phase != BrunoArrivederciPhase.None) return false;
            if (BrunoStandBarrier.IsHolding(caster)) return false;
            if (BrunoCombo.Of(caster)?.IsControllingStand == true) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return true;
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return false;
            var standCtrl = BrunoStandController.Of(caster);
            return standCtrl == null || !standCtrl.IsStandStunned(sim);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var target = caster.CastTarget;
            BrunoZipperPortal entryPortal = default;
            bool viaPortal = target.IsVector
                && TryResolvePortalPair(caster, target.Point, out entryPortal, out _, PortalReachRadius + 40f, PortalAimRadius + 40f);

            var standCtrl = BrunoStandController.Of(caster);
            if (viaPortal)
            {
                var toPortal = Simulation.SafeDirection(caster.Position, entryPortal.SurfacePosition, caster.Facing, out _);
                if (!caster.MoveTarget.HasValue && caster.Dash == null)
                    Simulation.Face(caster, toPortal, instant: true);
                if (standCtrl != null)
                {
                    var standPos = ComputeStandPortalSpot(sim, caster, standCtrl, entryPortal);
                    var standFace = Simulation.SafeDirection(standPos, entryPortal.SurfacePosition, toPortal, out _);
                    float hold = Math.Max(0.45f, CastTimeFor(caster) + 0.35f);
                    standCtrl.SummonOrCommandStand(sim, caster, standPos, standFace,
                        BrunoStandAction.HookWindup, actionDuration: CastTimeFor(caster) + 0.45f, holdDuration: hold);
                }
                return;
            }

            var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dir, instant: true);

            if (standCtrl != null)
            {
                var standPos = ComputeStandLaunchSpot(sim, caster, standCtrl, dir);
                float hold = Math.Max(0.45f, CastTimeFor(caster) + 0.35f);
                standCtrl.SummonOrCommandStand(sim, caster, standPos, dir,
                    BrunoStandAction.HookWindup, actionDuration: CastTimeFor(caster) + 0.45f, holdDuration: hold);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            BrunoZipperPortal entryPortal = default, exitPortal = default;
            bool viaPortal = target.IsVector
                && TryResolvePortalPair(caster, target.Point, out entryPortal, out exitPortal, PortalReachRadius + 40f, PortalAimRadius + 40f);

            var standCtrl = BrunoStandController.Of(caster);
            Unit stand = null;
            Vector2 dir;
            Vector2 launchOrigin;

            float castRange = EffectiveCastRange(caster);
            float projSpeed = EffectiveProjectileSpeed(caster);

            if (viaPortal)
            {
                dir = ComputePortalFireDirection(entryPortal, exitPortal, target.Point, target.Angle);
                var toEntry = Simulation.SafeDirection(caster.Position, entryPortal.SurfacePosition, caster.Facing, out _);
                if (!caster.MoveTarget.HasValue && caster.Dash == null)
                    Simulation.Face(caster, toEntry, instant: true);
                if (standCtrl != null)
                {
                    var standPos = ComputeStandPortalSpot(sim, caster, standCtrl, entryPortal);
                    var standFace = Simulation.SafeDirection(standPos, entryPortal.SurfacePosition, toEntry, out _);
                    float maxFlight = castRange / Math.Max(200f, projSpeed);
                    stand = standCtrl.SummonOrCommandStand(sim, caster, standPos, standFace,
                        BrunoStandAction.HookExtend, actionDuration: maxFlight + 0.35f, holdDuration: maxFlight + 0.30f);
                    if (stand != null)
                        standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, maxFlight + 1.4f);
                }
                launchOrigin = exitPortal.Position;
                ViaPortal = true;
                EntryPortalId = entryPortal.Id;
                ExitPortalId = exitPortal.Id;
                EntryPortalPos = entryPortal.SurfacePosition;
                EntryPortalStandPos = entryPortal.Position;
                ExitPortalPos = exitPortal.SurfacePosition;
                ExitPortalStandPos = exitPortal.Position;
                EntryPortalIsWall = entryPortal.IsWall;
                ExitPortalIsWall = exitPortal.IsWall;
                EntryPortalNormal = Simulation.SafeForwardOr(entryPortal.Normal, Vector2.UnitX);
                ExitPortalNormal = Simulation.SafeForwardOr(exitPortal.Normal, Vector2.UnitX);
            }
            else
            {
                dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
                if (!caster.MoveTarget.HasValue && caster.Dash == null)
                    Simulation.Face(caster, dir, instant: true);
                launchOrigin = caster.Position + dir * 92f;
                if (standCtrl != null)
                {
                    var standPos = ComputeStandLaunchSpot(sim, caster, standCtrl, dir);
                    float maxFlight = castRange / Math.Max(200f, projSpeed);
                    stand = standCtrl.SummonOrCommandStand(sim, caster, standPos, dir,
                        BrunoStandAction.HookExtend, actionDuration: maxFlight + 0.30f, holdDuration: maxFlight + 0.25f);
                    if (stand != null)
                    {
                        launchOrigin = stand.Position + dir * 42f;
                        standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, maxFlight + 1.2f);
                    }
                }
                ClearPortalState();
            }

            if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(launchOrigin.X, launchOrigin.Y))
                launchOrigin = viaPortal ? exitPortal.Position : (stand != null ? stand.Position : caster.Position);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel);
            var pp = ProjectileParams.Linear(radius: ProjectileRadius, level: lvl, destroyOnHit: true, dieWithSource: true);
            pp.StopOnTerrain = true;
            pp.StopOnProps = false;
            float maxDur = castRange / Math.Max(200f, projSpeed) + 0.25f;
            var proj = sim.LaunchProjectile(caster, this, dir, projSpeed, castRange, maxDur, pp, origin: launchOrigin);

            Phase = BrunoQPhase.Extending;
            ProjectileId = proj != null ? proj.Id : -1;
            VictimId = -1;
            HookOrigin = stand != null ? stand.Position : caster.Position;
            HookTip = launchOrigin;
            HookDirection = dir;
            PhaseElapsed = 0f;

            EmitCue(sim, caster, CueLaunch, viaPortal ? entryPortal.SurfacePosition : launchOrigin);
            if (viaPortal)
                EmitCue(sim, caster, CuePortalLaunch, exitPortal.SurfacePosition);
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) =>
            source != null && target != null
                ? sim.EstimateHitDamage(source, target, source.Agility * EffectiveHitDamageMultiplier(source), magical: true)
                : 0f;

        protected internal override bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
        {
            // Sticky Fingers' own detached arm snaps back on parry instead of flying back as a reflected fireball.
            if (Phase == BrunoQPhase.Extending && projectile != null && projectile.Id == ProjectileId)
                BeginRetract(sim, source, projectile.Position);
            return true;
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            if (projectile == null || projectile.Parried || target == null) return;
            if (Phase != BrunoQPhase.Extending || projectile.Id != ProjectileId) return;

            HookTip = target.Position;
            ProjectileId = -1;

            float hitDamage = source.Agility * EffectiveHitDamageMultiplier(source);
            float dealt = hitDamage > 0f ? sim.ApplyMagicalDamage(source, target, hitDamage, isDirect: false) : 0f;
            if (hitDamage > 0f && sim.WasHitCountered(source, target, dealt))
            {
                BeginRetract(sim, source, target.Position);
                return;
            }

            if (target.IsAlive)
                BrunoZipperMarkModifier.ApplyMarks(sim, source, target, 1);

            EmitCue(sim, source, CueHookHit, target.Position);

            // Non-combo interrupt-safety audit: never pull/interrupt combos, stun-immune skills, Reaction Charm, anchored/protected targets, or wards.
            if (!CanPullTarget(sim, source, target, projectile.Params.Level))
            {
                BeginRetract(sim, source, target.Position);
                return;
            }

            if (sim.IsAuthority)
            {
                sim.DisplaceUnit(target, this);
                target.MoveTarget = null;
                target.Knockback = null;
                target.AttackWardId = -1;
                target.AttackSwingRemaining = 0f;
                float holdDur = MaxPullDurationSafety + (ViaPortal ? PortalPullTransitDuration : 0f) + 0.30f;
                sim.ApplyModifier<BrunoZipperHookModifier>(target, source, holdDur);
            }

            Phase = BrunoQPhase.Pulling;
            VictimId = target.Id;
            PhaseElapsed = 0f;

            var standCtrl = BrunoStandController.Of(source);
            var stand = standCtrl?.GetActiveStand(sim);
            if (stand != null && !Simulation.IsEffectivelyStunned(stand))
            {
                var pullFocus = ViaPortal ? EntryPortalPos : target.Position;
                var toFocus = Simulation.SafeDirection(stand.Position, pullFocus, HookDirection, out _);
                standCtrl.AnchorFacing = toFocus;
                float standHold = MaxPullDurationSafety + (ViaPortal ? PortalPullTransitDuration : 0f);
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, standHold);
                standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, standHold + 0.8f);
                Simulation.Face(stand, toFocus, instant: true);
                BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.HookPull, standHold, pullFocus);
            }
        }

        protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
        {
            if (projectile == null || projectile.Id != ProjectileId) return;
            ProjectileId = -1;
            if (Phase == BrunoQPhase.Extending && reason != ProjectileEnd.Hit)
                BeginRetract(sim, source, projectile.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == BrunoQPhase.None) return;

            if (caster == null || !caster.IsAlive)
            {
                AbortHook(sim, caster, settleVictim: true);
                return;
            }

            var standCtrl = BrunoStandController.Of(caster);
            var stand = standCtrl?.GetActiveStand(sim);
            bool standBroken = stand == null || Simulation.IsEffectivelyStunned(stand) || stand.Knockback != null;
            if (stand != null)
                HookOrigin = stand.Position;
            else
                HookOrigin = caster.Position;

            PhaseElapsed += dt;

            if (Phase == BrunoQPhase.Extending)
            {
                var proj = FindProjectile(sim, ProjectileId);
                if (standBroken)
                {
                    if (proj != null) sim.DestroyProjectile(proj, silent: true);
                    ProjectileId = -1;
                    AbortHook(sim, caster, settleVictim: false);
                    return;
                }
                if (proj == null)
                {
                    ProjectileId = -1;
                    BeginRetract(sim, caster, HookTip);
                    return;
                }
                HookTip = proj.Position;
                if (standCtrl != null)
                {
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.14f);
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 0.90f);
                }
                return;
            }

            if (Phase == BrunoQPhase.Pulling)
            {
                var victim = sim.GetUnit(VictimId);
                bool victimStillHooked = victim != null && victim.IsAlive
                    && !victim.IsProtected && !victim.IsComboProtected && !victim.IsAnchored
                    && !sim.IsKnockbackBlocked(victim, caster)
                    && (!sim.IsAuthority || BrunoZipperHookModifier.Of(victim, caster) != null);

                if (standBroken || !victimStillHooked)
                {
                    ReleaseVictim(sim, caster, settleOnNav: true);
                    if (standBroken) AbortHook(sim, caster, settleVictim: false);
                    else BeginRetract(sim, caster, victim != null ? victim.Position : HookTip);
                    return;
                }

                // Keep Stand facing victim (or entry portal when hooking through zipper) until arrival.
                var standPos = stand.Position;
                var pullFocus = ViaPortal ? EntryPortalPos : victim.Position;
                var toFocus = Simulation.SafeDirection(standPos, pullFocus, HookDirection, out _);
                if (standCtrl != null)
                {
                    standCtrl.AnchorPosition = standCtrl.ClampToLeash(caster, standPos);
                    standCtrl.AnchorFacing = toFocus;
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.16f);
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.0f);
                    Simulation.Face(stand, toFocus, instant: true);
                }

                if (ViaPortal)
                {
                    var pullGoal = ExitPortalStandPos;
                    var delta = pullGoal - victim.Position;
                    float distSq = delta.LengthSquared();
                    float step = PullSpeed * dt;
                    if (distSq <= Math.Max(32f * 32f, step * step) || PhaseElapsed >= MaxPullDurationSafety)
                    {
                        victim.Position = pullGoal;
                        HookTip = ExitPortalPos;
                        Phase = BrunoQPhase.PortalTransit;
                        PhaseElapsed = 0f;
                        EmitCue(sim, caster, CuePortalTransit, ExitPortalPos);
                        return;
                    }
                    var nextPos = victim.Position + delta / MathF.Sqrt(distSq) * step;
                    victim.Position = nextPos;
                    HookTip = nextPos;
                    return;
                }

                var arriveSpot = ComputeArriveSpot(sim, caster, stand);
                var directDelta = arriveSpot - victim.Position;
                float directDistSq = directDelta.LengthSquared();
                float directStep = PullSpeed * dt;
                if (directDistSq <= Math.Max(28f * 28f, directStep * directStep) || PhaseElapsed >= MaxPullDurationSafety)
                {
                    FinishPullAndLaunch(sim, caster, stand, standCtrl, victim, arriveSpot, teleportedThroughPortal: false);
                    return;
                }

                var directNext = victim.Position + directDelta / MathF.Sqrt(directDistSq) * directStep;
                victim.Position = directNext;
                HookTip = directNext;
                return;
            }

            if (Phase == BrunoQPhase.PortalTransit)
            {
                var victim = sim.GetUnit(VictimId);
                bool victimStillHooked = victim != null && victim.IsAlive
                    && !victim.IsProtected && !victim.IsComboProtected && !victim.IsAnchored
                    && !sim.IsKnockbackBlocked(victim, caster)
                    && (!sim.IsAuthority || BrunoZipperHookModifier.Of(victim, caster) != null);

                if (standBroken || !victimStillHooked)
                {
                    ReleaseVictim(sim, caster, settleOnNav: true);
                    AbortHook(sim, caster, settleVictim: false);
                    return;
                }

                var standPos = stand.Position;
                var toEntry = Simulation.SafeDirection(standPos, EntryPortalPos, HookDirection, out _);
                if (standCtrl != null)
                {
                    standCtrl.AnchorPosition = standCtrl.ClampToLeash(caster, standPos);
                    standCtrl.AnchorFacing = toEntry;
                    standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.16f);
                    standCtrl.ActiveRemaining = Math.Max(standCtrl.ActiveRemaining, 1.0f);
                    Simulation.Face(stand, toEntry, instant: true);
                }
                victim.Position = ExitPortalStandPos;
                HookTip = ExitPortalPos;

                if (PhaseElapsed >= PortalPullTransitDuration)
                {
                    var arriveSpot = ComputePortalArriveSpot(sim, caster, stand);
                    FinishPullAndLaunch(sim, caster, stand, standCtrl, victim, arriveSpot, teleportedThroughPortal: true);
                }
                return;
            }

            if (Phase == BrunoQPhase.Retracting)
            {
                if (stand == null)
                {
                    ResetPhase();
                    return;
                }
                var retractGoal = ViaPortal ? ExitPortalPos : HookOrigin;
                var delta = retractGoal - HookTip;
                float distSq = delta.LengthSquared();
                float step = RetractSpeed * dt;
                if (distSq <= Math.Max(36f * 36f, step * step) || PhaseElapsed >= MaxRetractDurationSafety)
                {
                    ResetPhase();
                    if (BrunoStandCore.Of(stand) is BrunoStandCore core
                        && (core.Action == BrunoStandAction.HookExtend || core.Action == BrunoStandAction.HookPull))
                        core.SetAction(BrunoStandAction.Idle, 0f, default);
                    return;
                }
                HookTip += delta / MathF.Sqrt(distSq) * step;
            }
        }

        void FinishPullAndLaunch(Simulation sim, Unit caster, Unit stand, BrunoStandController standCtrl, Unit victim, Vector2 arriveSpot, bool teleportedThroughPortal)
        {
            RemoveHookModifier(victim, caster);
            if (sim.IsAuthority && victim.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(victim, sim.SettleOnNav(arriveSpot))
                    : sim.FindClearSpace(victim, arriveSpot);
                victim.Position = settled;
                if (teleportedThroughPortal)
                    victim.LastTeleportTick = sim.Tick;
                victim.MoveTarget = null;

                float launchDamage = caster.Agility * LaunchDamageMultiplier;
                float dealt = launchDamage > 0f ? sim.ApplyMagicalDamage(caster, victim, launchDamage, isDirect: true) : 0f;
                if (victim.IsAlive && (launchDamage <= 0f || !sim.WasHitCountered(caster, victim, dealt)))
                {
                    var popDir = Simulation.SafeDirection(stand.Position, settled, HookDirection, out _);
                    sim.ApplyKnockback(victim, caster, popDir, KnockupDistance, KnockupDuration, KnockupHeight, isDirect: true, source: this);
                    if (KnockupStunDuration > 0f && !victim.IsComboProtected && !victim.IsComboAnchored
                        && !Simulation.IgnoresActiveStun(victim) && !ReactionCharmModifier.IsStunGuarded(victim))
                        sim.ApplyModifier<RootModifier>(victim, caster, KnockupStunDuration);
                }
            }

            if (stand != null && standCtrl != null && !Simulation.IsEffectivelyStunned(stand))
            {
                var face = Simulation.SafeDirection(stand.Position, victim.Position, HookDirection, out _);
                standCtrl.AnchorFacing = face;
                standCtrl.AnchorOverrideRemaining = Math.Max(standCtrl.AnchorOverrideRemaining, 0.42f);
                Simulation.Face(stand, face, instant: true);
                BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.Uppercut, 0.55f, victim.Position);
            }

            EmitCue(sim, caster, CueHookLaunch, victim.Position);
            ResetPhase();
        }

        void BeginRetract(Simulation sim, Unit caster, Vector2 fromPos)
        {
            Phase = BrunoQPhase.Retracting;
            ProjectileId = -1;
            VictimId = -1;
            HookTip = Simulation.IsFinite(fromPos) ? fromPos : HookTip;
            PhaseElapsed = 0f;

            var stand = BrunoStandController.Of(caster)?.GetActiveStand(sim);
            if (stand != null && !Simulation.IsEffectivelyStunned(stand))
                BrunoStandCore.Of(stand)?.SetAction(BrunoStandAction.HookPull, 0.32f, HookTip);

            EmitCue(sim, caster, CueHookRetract, HookTip);
        }

        void AbortHook(Simulation sim, Unit caster, bool settleVictim)
        {
            if (ProjectileId >= 0)
            {
                var proj = FindProjectile(sim, ProjectileId);
                if (proj != null) sim.DestroyProjectile(proj, silent: true);
                ProjectileId = -1;
            }
            ReleaseVictim(sim, caster, settleVictim);
            ResetPhase();
        }

        void ReleaseVictim(Simulation sim, Unit caster, bool settleOnNav)
        {
            if (VictimId < 0) return;
            var victim = sim.GetUnit(VictimId);
            VictimId = -1;
            if (victim == null) return;
            RemoveHookModifier(victim, caster);
            if (settleOnNav && sim.IsAuthority && victim.IsAlive)
            {
                var settled = sim.Nav != null && sim.Nav.IsLoaded
                    ? sim.FindClearSpace(victim, sim.SettleOnNav(victim.Position))
                    : sim.FindClearSpace(victim, victim.Position);
                victim.Position = settled;
            }
        }

        static void RemoveHookModifier(Unit victim, Unit caster)
        {
            if (victim == null) return;
            for (int i = victim.modifiers.Count - 1; i >= 0; i--)
                if (victim.modifiers[i] is BrunoZipperHookModifier m && (caster == null || m.Caster == caster))
                    victim.modifiers.RemoveAt(i);
        }

        static bool CanPullTarget(Simulation sim, Unit source, Unit target, int hookLevel)
        {
            if (target == null || !target.IsAlive || target.Kind == UnitKind.Ward) return false;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored || target.IsProtected) return false;
            if (target.Casting != null && target.Casting.IsCombo) return false;
            if (Simulation.IgnoresActiveStun(target) || ReactionCharmModifier.IsStunGuarded(target)) return false;
            if (sim.IsKnockbackBlocked(target, source)) return false;
            if (target.Dash is DashState d)
            {
                if (d.AbilityIndex >= 0 && d.AbilityIndex < target.abilities.Count)
                {
                    var dashAb = target.abilities[d.AbilityIndex];
                    if (dashAb.IsCombo || dashAb.IgnoresStunDuringDash(target, d) || dashAb.DeflectsClashingAttacks(target, d))
                        return false;
                }
                if (d.Params.Level > hookLevel)
                    return false;
            }
            return true;
        }

        static Vector2 ComputeStandLaunchSpot(Simulation sim, Unit caster, BrunoStandController ctrl, Vector2 dir)
        {
            var desired = caster.Position + dir * 105f;
            desired = ctrl.ClampToLeash(caster, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.ClampBlink(caster.Position, desired);
            return desired;
        }

        static Vector2 ComputeStandPortalSpot(Simulation sim, Unit caster, BrunoStandController ctrl, in BrunoZipperPortal entryPortal)
        {
            var toCaster = Simulation.SafeDirection(entryPortal.SurfacePosition, caster.Position,
                entryPortal.IsWall ? entryPortal.Normal : -caster.Facing, out double distToPortal);
            Vector2 desired = distToPortal >= 120.0
                ? entryPortal.Position + toCaster * Math.Min(108f, (float)distToPortal * 0.45f)
                : entryPortal.Position + (entryPortal.IsWall ? entryPortal.Normal : toCaster) * 96f;
            desired = ctrl.ClampToLeash(caster, desired);
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.SettleOnNav(sim.ClampBlink(caster.Position, desired));
            return desired;
        }

        Vector2 ComputeArriveSpot(Simulation sim, Unit caster, Unit stand)
        {
            var anchor = stand != null ? stand.Position : caster.Position;
            var dir = Simulation.SafeForwardOr(HookDirection, caster.Facing);
            var desired = anchor + dir * ArriveDistance;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.SettleOnNav(sim.ClampBlink(anchor, desired));
            return desired;
        }

        Vector2 ComputePortalArriveSpot(Simulation sim, Unit caster, Unit stand)
        {
            var anchor = stand != null ? stand.Position : caster.Position;
            var toEntry = Simulation.SafeDirection(anchor, EntryPortalStandPos, caster.Facing, out double distToEntry);
            // Pop victim out right at the mouth of Entry Portal A directly in front of Sticky Fingers!
            var desired = distToEntry > 40.0
                ? anchor + toEntry * Math.Min(ArriveDistance, (float)distToEntry)
                : EntryPortalStandPos;
            if (sim.Nav != null && sim.Nav.IsLoaded)
                desired = sim.SettleOnNav(sim.ClampBlink(anchor, desired));
            return desired;
        }

        static Projectile FindProjectile(Simulation sim, int id)
        {
            if (sim == null || id < 0) return null;
            var list = sim.Projectiles;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == id) return list[i];
            return null;
        }

        void ClearPortalState()
        {
            ViaPortal = false;
            EntryPortalId = -1;
            ExitPortalId = -1;
            EntryPortalPos = default;
            EntryPortalStandPos = default;
            ExitPortalPos = default;
            ExitPortalStandPos = default;
            EntryPortalIsWall = false;
            ExitPortalIsWall = false;
            EntryPortalNormal = Vector2.UnitX;
            ExitPortalNormal = Vector2.UnitX;
        }

        void ResetPhase()
        {
            Phase = BrunoQPhase.None;
            ProjectileId = -1;
            VictimId = -1;
            PhaseElapsed = 0f;
            ClearPortalState();
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos)
        {
            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: cue);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            AbortHook(sim, caster, settleVictim: true);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            AbortHook(sim, caster, settleVictim: true);
        }

        internal override bool HasSnapshotState =>
            Phase != BrunoQPhase.None || ProjectileId >= 0 || VictimId >= 0 || PhaseElapsed > 0f || ViaPortal;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(ProjectileId);
            w.Write(VictimId);
            w.Write(HookOrigin.X); w.Write(HookOrigin.Y);
            w.Write(HookTip.X); w.Write(HookTip.Y);
            w.Write(HookDirection.X); w.Write(HookDirection.Y);
            w.Write(PhaseElapsed);
            w.Write(ViaPortal);
            if (ViaPortal)
            {
                w.Write(EntryPortalId);
                w.Write(ExitPortalId);
                w.Write(EntryPortalPos.X); w.Write(EntryPortalPos.Y);
                w.Write(EntryPortalStandPos.X); w.Write(EntryPortalStandPos.Y);
                w.Write(ExitPortalPos.X); w.Write(ExitPortalPos.Y);
                w.Write(ExitPortalStandPos.X); w.Write(ExitPortalStandPos.Y);
                w.Write(EntryPortalIsWall);
                w.Write(ExitPortalIsWall);
                w.Write(EntryPortalNormal.X); w.Write(EntryPortalNormal.Y);
                w.Write(ExitPortalNormal.X); w.Write(ExitPortalNormal.Y);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phase = r.ReadByte();
            int projId = r.ReadInt32();
            int victimId = r.ReadInt32();
            float ox = r.ReadSingle(), oy = r.ReadSingle();
            float tx = r.ReadSingle(), ty = r.ReadSingle();
            float dx = r.ReadSingle(), dy = r.ReadSingle();
            float elapsed = r.ReadSingle();
            bool viaPortal = r.ReadBoolean();

            int entryId = -1, exitId = -1;
            float epx = 0f, epy = 0f, esx = 0f, esy = 0f;
            float xpx = 0f, xpy = 0f, xsx = 0f, xsy = 0f;
            bool eWall = false, xWall = false;
            float enx = 1f, eny = 0f, xnx = 1f, xny = 0f;
            if (viaPortal)
            {
                entryId = r.ReadInt32();
                exitId = r.ReadInt32();
                epx = r.ReadSingle(); epy = r.ReadSingle();
                esx = r.ReadSingle(); esy = r.ReadSingle();
                xpx = r.ReadSingle(); xpy = r.ReadSingle();
                xsx = r.ReadSingle(); xsy = r.ReadSingle();
                eWall = r.ReadBoolean();
                xWall = r.ReadBoolean();
                enx = r.ReadSingle(); eny = r.ReadSingle();
                xnx = r.ReadSingle(); xny = r.ReadSingle();
            }

            if (phase > (byte)BrunoQPhase.PortalTransit
                || victimId < -1 || victimId >= sim.Units.Count
                || !float.IsFinite(ox) || !float.IsFinite(oy)
                || !float.IsFinite(tx) || !float.IsFinite(ty)
                || !float.IsFinite(dx) || !float.IsFinite(dy)
                || !(elapsed >= 0f) || float.IsInfinity(elapsed)
                || !float.IsFinite(epx) || !float.IsFinite(epy)
                || !float.IsFinite(esx) || !float.IsFinite(esy)
                || !float.IsFinite(xpx) || !float.IsFinite(xpy)
                || !float.IsFinite(xsx) || !float.IsFinite(xsy)
                || !float.IsFinite(enx) || !float.IsFinite(eny)
                || !float.IsFinite(xnx) || !float.IsFinite(xny))
                throw new InvalidDataException("Bad BrunoQ state.");

            Phase = (BrunoQPhase)phase;
            ProjectileId = projId;
            VictimId = victimId;
            HookOrigin = new Vector2(ox, oy);
            HookTip = new Vector2(tx, ty);
            HookDirection = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX);
            PhaseElapsed = elapsed;
            ViaPortal = viaPortal;
            EntryPortalId = entryId;
            ExitPortalId = exitId;
            EntryPortalPos = new Vector2(epx, epy);
            EntryPortalStandPos = new Vector2(esx, esy);
            ExitPortalPos = new Vector2(xpx, xpy);
            ExitPortalStandPos = new Vector2(xsx, xsy);
            EntryPortalIsWall = eWall;
            ExitPortalIsWall = xWall;
            EntryPortalNormal = Simulation.SafeForwardOr(new Vector2(enx, eny), Vector2.UnitX);
            ExitPortalNormal = Simulation.SafeForwardOr(new Vector2(xnx, xny), Vector2.UnitX);
        }

        internal override void ResetSnapshotState()
        {
            ResetPhase();
            HookOrigin = default;
            HookTip = default;
            HookDirection = Vector2.UnitX;
        }
    }
}
