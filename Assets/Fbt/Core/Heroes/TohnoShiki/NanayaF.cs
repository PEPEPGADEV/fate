using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum NanayaFPhase : byte
    {
        None = 0,
        Climbing = 1,
        Planning = 2,
        Dashing = 3,
        WallKickPause = 4,
        Vaulting = 5,
    }

    /// <summary>Single planned waypoint in <see cref="NanayaF"/>'s wall-kick parkour chain.</summary>
    public struct NanayaFNode
    {
        public Vector2 Pos;
        public float Height;
        public int BuildingId;
        public bool IsWall;
        public bool IsWallCling;
        /// <summary>Outward horizontal wall unit normal in sim XY (zero for roof perch or ground landing).</summary>
        public Vector2 Normal;
    }

    /// <summary>
    /// Nanaya Shiki F (<c>nanaya_f</c>, Sensa / Сэнса — Цепь рикошетов):
    /// leaps onto a targeted Fuyuki building wall/roof (<see cref="MapNavGrid.Buildings"/>), perches above
    /// the street to plan a lightning-fast chain of wall-kick rebounds across nearby buildings (<c>Q</c>) and
    /// launches (<c>W</c>) through the planned polyline at accelerating speed, slicing every enemy along each
    /// crossing with escalating LVL 2 damage and crisp mid-air wall-kick bursts.
    /// </summary>
    public sealed class NanayaF : Ability, IBuildingTargetAbility, IWallChainPreviewAbility, ICaptureZoneExcludedAbility, IPassiveStatsAbility
    {
        public const string Name = "nanaya_f";
        public const int MaxTotalNodes = 6; // perch + up to 4 wall rebounds + final ground landing
        public const float BuildingSnapRadius = 120f;
        public const float MaxSurfaceSnapRadius = 220f;
        public const float FallbackWallStandOff = 42f;
        public const float MinSegmentLength = 60f;
        public const float StreetSwoopHeight = 72f;

        public const int CueClimb = 1;
        public const int CuePerchReady = 2;
        public const int CuePlanNode = 3;
        public const int CueDashSegment = 4;
        public const int CueWallKick = 5;
        public const int CueSegmentHit = 6;
        public const int CueLandFinish = 7;
        public const int CueCancelDrop = 8;
        public const int CueVault = 9;
        public const int CueFinalStrike = 10;

        public int CombatLevel { get; set; } = 2;
        public float CancelCooldown { get; private set; } = 6.0f;
        public float ClimbRange { get; private set; } = 1050f;
        public float ClimbDuration { get; private set; } = 0.26f;
        public float VaultRange { get; private set; } = 1650f;
        public float VaultDuration { get; private set; } = 0.28f;
        public float VaultArcHeight { get; private set; } = 210f;
        public int MaxVaults { get; private set; } = 3;
        public float DefaultPerchHeight { get; private set; } = 300f;
        public float MinPerchHeight { get; private set; } = 160f;
        public float MaxPerchHeight { get; private set; } = 1600f;
        public float DefaultWallKickHeight { get; private set; } = 220f;
        public float MinWallKickHeight { get; private set; } = 150f;
        public float MaxWallKickHeight { get; private set; } = 420f;
        public float PlanDuration { get; private set; } = 0f;
        public int MaxWallBounces { get; private set; } = 4;
        public float BounceRange { get; private set; } = 1550f;
        public float FinalDiveRange { get; private set; } = 1050f;
        public float WallKickPauseDuration { get; private set; } = 0.08f;
        public float BaseDashSpeed { get; private set; } = 2050f;
        public float FinalDiveSpeed { get; private set; } = 1350f;
        public float SpeedBonusPerBouncePct { get; private set; } = 15f;
        public float DashHitRadius { get; private set; } = 135f;
        public float DashHitForwardRadius { get; private set; } = 40f;
        public float FinalHitRadius { get; private set; } = 175f;
        public float FinalForwardRadius { get; private set; } = 110f;
        public float PassThroughAfterHit { get; private set; } = 210f;
        public float HomingCorridorRadius { get; private set; } = 340f;
        public float CollisionRadius { get; private set; } = 95f;
        public float BaseDamageMult { get; private set; } = 1.70f;
        public float FinalDamageMult { get; private set; } = 2.80f;
        public float DamageBonusPerBounceMult { get; private set; } = 0.50f;
        public float RepeatHitDamageScale { get; private set; } = 0.70f;
        public float PassStunDuration { get; private set; } = 0f;
        public float FinalStunDuration { get; private set; } = 1.00f;
        public float PostLandLock { get; private set; } = 0.20f;

        public NanayaFPhase Phase { get; internal set; }
        public float Timer { get; internal set; }
        public Vector2 StartPos { get; internal set; }
        public float StartHeight { get; internal set; }
        public Vector2 PerchPos { get; internal set; }
        public float PerchHeight { get; internal set; }
        public int PerchBuildingId { get; internal set; } = -1;
        public bool PerchIsWallCling { get; internal set; }
        public Vector2 PerchNormal { get; internal set; }
        public Vector2 CurrentWallKickNormal { get; internal set; }
        public byte StartZone { get; internal set; } = MapNavGrid.ZoneOutside;
        public Vector2 FallbackGroundPos { get; internal set; }
        public float CasterHeight { get; internal set; }
        public int CurrentSegment { get; internal set; }
        public int BouncesCompleted { get; internal set; }
        public int VaultsUsed { get; internal set; }
        public Vector2 SegmentFromPos { get; internal set; }
        public Vector2 SegmentToPos { get; internal set; }
        public float SegmentFromHeight { get; internal set; }
        public float SegmentToHeight { get; internal set; }
        public float SegmentDuration { get; internal set; }
        public float SegmentElapsed { get; internal set; }
        public bool CurrentSegmentToWall { get; internal set; }
        public bool IsCurrentSegmentFinal { get; internal set; }
        public bool IsCurrentSegmentStrikePlunge { get; internal set; }
        public bool SegmentHitCountered { get; internal set; }
        public int HomingTargetId { get; internal set; } = -1;

        // Exact strike trajectory metadata captured at OnDashHit and preserved past FinalStrike ResetState()
        // so View always aligns hit slashes to the true dash segment (never stale/reversed/post-hit-clamped).
        public Vector2 LastStrikeFromPos { get; internal set; }
        public float LastStrikeFromHeight { get; internal set; }
        public Vector2 LastStrikeToPos { get; internal set; }
        public Vector2 LastStrikeDir { get; internal set; }
        public float LastStrikeCasterHeight { get; internal set; }
        public int LastStrikeBounceIndex { get; internal set; }
        public bool LastStrikeIsFinal { get; internal set; }

        readonly List<NanayaFNode> nodes = new List<NanayaFNode>(MaxTotalNodes);
        readonly List<int> hitUnitIds = new List<int>(8);
        readonly List<int> hitUnitCounts = new List<int>(8);

        public IReadOnlyList<NanayaFNode> Nodes => nodes;
        public NanayaFRouteOrder RouteQ { get; internal set; }
        public NanayaFRouteOrder RouteW { get; internal set; }

        public bool IsActive => Phase != NanayaFPhase.None;
        public bool IsPlanning => Phase == NanayaFPhase.Planning;

        public int WallBouncesPlanned
        {
            get
            {
                int count = 0;
                for (int i = 1; i < nodes.Count; i++)
                    if (nodes[i].IsWall) count++;
                return count;
            }
        }

        public bool HasGroundEnd => nodes.Count >= 2 && !nodes[nodes.Count - 1].IsWall;
        public Vector2 LastNodePos => nodes.Count > 0 ? nodes[nodes.Count - 1].Pos : PerchPos;
        public int LastBuildingId => nodes.Count > 0 ? nodes[nodes.Count - 1].BuildingId : PerchBuildingId;

        public static NanayaF Of(Unit unit) => unit?.FindAbility<NanayaF>();

        public static NanayaF FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            float minPerch = Math.Clamp(Kv1.Float(values, "min_perch_height", 160f), 80f, 500f);
            float maxPerch = Math.Clamp(Kv1.Float(values, "max_perch_height", 1600f), minPerch, 2400f);
            float minKick = Math.Clamp(Kv1.Float(values, "min_wall_kick_height", 150f), 80f, 500f);
            float maxKick = Math.Clamp(Kv1.Float(values, "max_wall_kick_height", 420f), minKick, 1200f);
            return new NanayaF
            {
                CombatLevel = Math.Max(1, (int)MathF.Round(Kv1.Float(kv, "CombatLevel", 2f))),
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0f)),
                Cooldown = Math.Max(1.0f, Kv1.Float(values, "custom_cooldown", 30.0f)),
                CancelCooldown = Math.Max(0.5f, Kv1.Float(values, "cancel_cooldown", 6.0f)),
                ClimbRange = Math.Max(150f, Kv1.Float(values, "climb_range", 1050f)),
                ClimbDuration = Math.Clamp(Kv1.Float(values, "climb_duration", 0.26f), 0.06f, 1.2f),
                VaultRange = Math.Max(200f, Kv1.Float(values, "vault_range", 1650f)),
                VaultDuration = Math.Clamp(Kv1.Float(values, "vault_duration", 0.28f), 0.08f, 1.4f),
                VaultArcHeight = Math.Clamp(Kv1.Float(values, "vault_arc_height", 210f), 40f, 500f),
                MaxVaults = Math.Clamp((int)MathF.Round(Kv1.Float(values, "max_vaults", 3f)), 0, 8),
                DefaultPerchHeight = Math.Clamp(Kv1.Float(values, "default_perch_height", 300f), minPerch, maxPerch),
                MinPerchHeight = minPerch,
                MaxPerchHeight = maxPerch,
                DefaultWallKickHeight = Math.Clamp(Kv1.Float(values, "default_wall_kick_height", 220f), minKick, maxKick),
                MinWallKickHeight = minKick,
                MaxWallKickHeight = maxKick,
                PlanDuration = Math.Max(0f, Kv1.Float(values, "plan_duration", 0f)),
                MaxWallBounces = Math.Clamp((int)MathF.Round(Kv1.Float(values, "max_wall_bounces", 4f)), 1, MaxTotalNodes - 2),
                BounceRange = Math.Max(200f, Kv1.Float(values, "bounce_range", 1550f)),
                FinalDiveRange = Math.Max(200f, Kv1.Float(values, "final_dive_range", 1050f)),
                WallKickPauseDuration = Math.Clamp(Kv1.Float(values, "wall_kick_pause", 0.08f), 0.02f, 0.40f),
                BaseDashSpeed = Math.Max(600f, Kv1.Float(values, "base_dash_speed", 2050f)),
                FinalDiveSpeed = Math.Max(500f, Kv1.Float(values, "final_dive_speed", 1350f)),
                SpeedBonusPerBouncePct = Math.Clamp(Kv1.Float(values, "speed_bonus_per_bounce_pct", 15f), 0f, 60f),
                DashHitRadius = Math.Max(40f, Kv1.Float(values, "dash_hit_radius", 135f)),
                DashHitForwardRadius = Math.Clamp(Kv1.Float(values, "dash_hit_forward_radius", 40f), 15f, 160f),
                FinalHitRadius = Math.Max(60f, Kv1.Float(values, "final_hit_radius", 175f)),
                FinalForwardRadius = Math.Clamp(Kv1.Float(values, "final_forward_radius", 110f), 25f, 200f),
                PassThroughAfterHit = Math.Clamp(Kv1.Float(values, "pass_through_after_hit", 210f), 80f, 600f),
                HomingCorridorRadius = Math.Clamp(Kv1.Float(values, "homing_corridor_radius", 340f), 0f, 600f),
                CollisionRadius = Math.Max(40f, Kv1.Float(values, "collision_radius", 95f)),
                BaseDamageMult = Math.Max(0f, Kv1.Float(values, "base_damage_mult", 1.70f)),
                FinalDamageMult = Math.Max(0f, Kv1.Float(values, "final_damage_mult", 2.80f)),
                DamageBonusPerBounceMult = Math.Max(0f, Kv1.Float(values, "damage_bonus_per_bounce_mult", 0.50f)),
                RepeatHitDamageScale = Math.Clamp(Kv1.Float(values, "repeat_hit_damage_scale", 0.70f), 0.1f, 1f),
                PassStunDuration = Math.Max(0f, Kv1.Float(values, "pass_stun_duration", 0f)),
                FinalStunDuration = Math.Max(0f, Kv1.Float(values, "final_stun_duration", 1.00f)),
                PostLandLock = Math.Max(0f, Kv1.Float(values, "post_land_lock", 0.20f)),
            };
        }

        public float EffectiveSegmentSpeed(Unit caster, int bouncesCompleted) =>
            BaseDashSpeed * (1f + Math.Max(0, bouncesCompleted) * SpeedBonusPerBouncePct * 0.01f)
            * TohnoShikiD.NanayaDashSpeedMultiplier(caster);

        public float EffectiveFinalDiveSpeed(Unit caster, int bouncesCompleted) =>
            FinalDiveSpeed * (1f + Math.Max(0, bouncesCompleted) * (SpeedBonusPerBouncePct * 0.80f) * 0.01f)
            * TohnoShikiD.NanayaDashSpeedMultiplier(caster);

        public float RawSegmentDamage(Unit caster, int bouncesCompleted) =>
            (caster?.Agility ?? 0f) * (BaseDamageMult + Math.Max(0, bouncesCompleted) * DamageBonusPerBounceMult);

        public float RawFinalDiveDamage(Unit caster, int bouncesCompleted) =>
            (caster?.Agility ?? 0f) * (FinalDamageMult + Math.Max(0, bouncesCompleted) * DamageBonusPerBounceMult);

        public float RawMaxBounceDamage(Unit caster) => RawFinalDiveDamage(caster, MaxWallBounces);

        public override int BaseCombatLevel => CombatLevel;
        public override int EffectiveCombatLevel(Unit caster) => Simulation.BoostCombatLevel(caster, CombatLevel);
        public override DamageKind DamageKind => DamageKind.Pure;
        public override float RangeHint => Phase == NanayaFPhase.Planning ? VaultRange : ClimbRange;
        public override bool AimOnHudClick => Phase == NanayaFPhase.None || Phase == NanayaFPhase.Planning;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;

        public override Ability AltSlotAbility(Simulation sim, Unit caster) => null;

        internal override bool IsHiddenSlot(Unit caster) => !TohnoShikiD.IsPureNanaya(caster);

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            TohnoShikiD.IsPureNanaya(caster) && base.CanUseInCurrentState(sim, caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            TohnoShikiD.IsPureNanaya(caster)
            && (Phase == NanayaFPhase.None || Phase == NanayaFPhase.Planning)
            && (Phase == NanayaFPhase.Planning || !caster.IsRooted);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (Phase == NanayaFPhase.Planning) return true;
            return TryResolveClimbBuilding(sim, caster, target, out _, out _, out _, out _, out _, out _);
        }

        internal override bool AffectsUnitHeight => true;
        internal override bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            if (owner == null || !owner.IsAlive || !IsActive || baseRadius <= 0f)
            {
                profile = default;
                return false;
            }
            // Perched/airborne above Fuyuki streets: own building roof/facade never blinds Nanaya's downward sight.
            profile = VisionProfile.Circle(baseRadius, unobstructed: true);
            return true;
        }
        internal override bool BlocksActions(Unit caster) =>
            Phase == NanayaFPhase.Climbing || Phase == NanayaFPhase.Vaulting
            || Phase == NanayaFPhase.Dashing || Phase == NanayaFPhase.WallKickPause;

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (Phase == NanayaFPhase.Climbing || Phase == NanayaFPhase.Vaulting || Phase == NanayaFPhase.WallKickPause)
                return true;
            if (Phase != NanayaFPhase.Planning)
                return false;

            if (order.Kind == OrderKind.Stop || order.Kind == OrderKind.Move)
                return false;
            if (order.Kind == OrderKind.Cast && (uint)order.AbilityIndex < (uint)caster.abilities.Count)
            {
                var slot = caster.abilities[order.AbilityIndex];
                var nr = NanayaR.Of(caster);
                if (slot == CastFrom || slot == this
                    || (RouteQ != null && slot == RouteQ.CastFrom)
                    || (RouteW != null && slot == RouteW.CastFrom)
                    || (nr != null && (slot == nr || slot == nr.CastFrom)))
                {
                    return false;
                }
            }
            return true;
        }

        internal override bool AllowsOrderBuffering(Unit caster) => Phase == NanayaFPhase.None;

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit) =>
            Phase != NanayaFPhase.None && unit == owner ? Math.Max(0f, CasterHeight) : 0f;

        bool ICaptureZoneExcludedAbility.IsExcludedFromCaptureZone(Unit caster) =>
            Phase == NanayaFPhase.Climbing || Phase == NanayaFPhase.Planning || Phase == NanayaFPhase.Vaulting;

        bool IPassiveStatsAbility.GrantsPersistentInvisibility(Unit owner) =>
            Phase == NanayaFPhase.Planning && owner != null && owner.IsAlive;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Phase == NanayaFPhase.Planning && PlanDuration > 0.01f)
            {
                remainingSeconds = Math.Max(0f, PlanDuration - Timer);
                return Math.Clamp(remainingSeconds / PlanDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override (int current, int max) SlotCounter(Unit caster) =>
            Phase == NanayaFPhase.Planning ? (WallBouncesPlanned, MaxWallBounces) : (0, 0);

        public override bool TryGetRangeOrigin(Simulation sim, Unit caster, out Vector2 origin)
        {
            if (Phase == NanayaFPhase.Planning)
            {
                origin = PerchPos;
                return true;
            }
            origin = default;
            return false;
        }

        internal Ability OverridePlanningSlot(Ability slot)
        {
            if (Phase != NanayaFPhase.Planning || slot == null) return null;
            if (RouteQ != null && RouteQ.CastFrom == slot) return RouteQ;
            if (RouteW != null && RouteW.CastFrom == slot) return RouteW;
            return null;
        }

        // IBuildingTargetAbility (initial climb onto a building, OR live wall-to-wall vault while perched)
        public float BuildingCastRange(Unit caster) => Phase == NanayaFPhase.Planning ? VaultRange : ClimbRange;
        public bool BuildingAllowsGroundFallback(Unit caster) => Phase == NanayaFPhase.Planning;
        public Vector2 BuildingRangeOrigin(Unit caster) => Phase == NanayaFPhase.Planning ? PerchPos : (caster?.Position ?? default);
        public bool ShouldHighlightBuildings(Simulation sim, Unit caster) =>
            TohnoShikiD.IsPureNanaya(caster)
            && (Phase == NanayaFPhase.None || (Phase == NanayaFPhase.Planning && VaultsUsed < MaxVaults));

        public bool IsBuildingTargetValid(Simulation sim, Unit caster, int buildingId, out string rejectReason)
        {
            rejectReason = null;
            if (sim?.Nav == null || !sim.Nav.IsLoaded || caster == null)
            {
                rejectReason = "НУЖНО ЗДАНИЕ";
                return false;
            }
            var b = sim.Nav.GetBuilding(buildingId);
            if (b == null)
            {
                rejectReason = "НУЖНО ЗДАНИЕ";
                return false;
            }
            if (Phase == NanayaFPhase.Planning)
            {
                if (VaultsUsed >= MaxVaults)
                {
                    rejectReason = "МАКСИМУМ ПРЫЖКОВ";
                    return false;
                }
                if (buildingId == PerchBuildingId)
                {
                    rejectReason = "НУЖНА ДРУГАЯ СТЕНА";
                    return false;
                }
                if (StartZone != MapNavGrid.ZoneOutside && b.Zone != StartZone)
                {
                    rejectReason = "НЕДОСТУПНО";
                    return false;
                }
                float vd2 = b.DistanceToEdgeSq(PerchPos, sim.Nav.Cell * 0.5f, out _);
                if (vd2 > VaultRange * VaultRange)
                {
                    rejectReason = "СЛИШКОМ ДАЛЕКО";
                    return false;
                }
                return true;
            }
            byte heroZone = sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
            if (heroZone != MapNavGrid.ZoneOutside && b.Zone != heroZone)
            {
                rejectReason = "НУЖНО ЗДАНИЕ";
                return false;
            }
            float d2 = b.DistanceToEdgeSq(caster.Position, sim.Nav.Cell * 0.5f, out _);
            if (d2 > ClimbRange * ClimbRange)
            {
                rejectReason = "СЛИШКОМ ДАЛЕКО";
                return false;
            }
            return true;
        }

        // IWallChainPreviewAbility
        public bool IsWallChainPlanning(Unit caster) => Phase == NanayaFPhase.Planning && nodes.Count > 0;
        public bool IsWallChainClosed(Unit caster) => HasGroundEnd;
        public bool CanAddWallChainBounce(Unit caster) =>
            Phase == NanayaFPhase.Planning && !HasGroundEnd && WallBouncesPlanned < MaxWallBounces;
        public bool IsWallChainReleaseAbility(Unit caster, Ability ability) => ability != null && ability == RouteW;
        public float WallChainBounceRange(Unit caster) => BounceRange;
        public float WallChainFinalDiveRange(Unit caster) => FinalDiveRange;

        public int GetWallChainNodes(Unit caster, Span<Vector4> dest)
        {
            if (Phase != NanayaFPhase.Planning || dest.Length == 0) return 0;
            int count = Math.Min(nodes.Count, dest.Length);
            for (int i = 0; i < count; i++)
            {
                var n = nodes[i];
                dest[i] = new Vector4(n.Pos.X, n.Pos.Y, n.Height, n.IsWall ? 1f : 0f);
            }
            return count;
        }

        public int GetWallChainNodeNormals(Unit caster, Span<Vector3> dest)
        {
            if (Phase != NanayaFPhase.Planning || dest.Length == 0) return 0;
            int count = Math.Min(nodes.Count, dest.Length);
            for (int i = 0; i < count; i++)
            {
                var n = nodes[i];
                dest[i] = new Vector3(n.Normal.X, n.Normal.Y, n.IsWallCling ? 1f : 0f);
            }
            return count;
        }

        public bool TryResolveWallChainGroundLanding(Simulation sim, Unit caster, Vector2 aimPoint, out Vector2 landPoint)
        {
            landPoint = default;
            if (Phase != NanayaFPhase.Planning || nodes.Count == 0 || !Simulation.IsFinite(aimPoint))
                return false;
            var origin = LastNodePos;
            if (!TryResolveGroundLanding(sim, origin, aimPoint, out landPoint))
                landPoint = ResolveFallbackExitForNode(sim, nodes[nodes.Count - 1]);
            return Simulation.IsFinite(landPoint);
        }

        public bool TryGetWallChainSegmentStrikeTarget(
            Simulation sim,
            Unit caster,
            Vector2 fromPos,
            Vector2 toPos,
            bool toWall,
            out int targetUnitId,
            out Vector2 targetPos)
        {
            targetUnitId = -1;
            targetPos = default;
            if (Phase != NanayaFPhase.Planning || sim == null || caster == null)
                return false;
            var found = toWall
                ? FindBounceStrikeTarget(sim, caster, fromPos, toPos)
                : FindHomingTarget(sim, caster, fromPos, toPos);
            if (found == null) return false;
            targetUnitId = found.Id;
            targetPos = found.Position;
            return true;
        }

        internal bool IsNextBounceBuildingValid(Simulation sim, Unit caster, int buildingId, out string rejectReason)
        {
            rejectReason = null;
            if (Phase != NanayaFPhase.Planning || sim?.Nav == null || !sim.Nav.IsLoaded || caster == null)
            {
                rejectReason = "НЕ ГОТОВО";
                return false;
            }
            if (HasGroundEnd)
            {
                rejectReason = "ЦЕПЬ ЗАВЕРШЕНА";
                return false;
            }
            if (WallBouncesPlanned >= MaxWallBounces)
            {
                rejectReason = "МАКСИМУМ ОТСКОКОВ";
                return false;
            }
            var b = sim.Nav.GetBuilding(buildingId);
            if (b == null)
            {
                rejectReason = "НУЖНО ЗДАНИЕ";
                return false;
            }
            if (StartZone != MapNavGrid.ZoneOutside && b.Zone != StartZone)
            {
                rejectReason = "НЕДОСТУПНО";
                return false;
            }
            if (buildingId == LastBuildingId)
            {
                rejectReason = "НУЖНА ДРУГАЯ СТЕНА";
                return false;
            }
            float d2 = b.DistanceToEdgeSq(LastNodePos, sim.Nav.Cell * 0.5f, out _);
            if (d2 > BounceRange * BounceRange)
            {
                rejectReason = "СЛИШКОМ ДАЛЕКО";
                return false;
            }
            return true;
        }

        // Cooldown is applied explicitly when launching the chain (full CD) or cancelling (short CD).
        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) { }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (Phase == NanayaFPhase.Planning)
            {
                if (!caster.IsRooted && VaultsUsed < MaxVaults
                    && TryResolveVaultBuilding(sim, caster, target, out var nextB, out var wallPos, out var nextPerchPos,
                        out float nextPerchHeight, out bool nextIsWallCling, out var nextPerchNormal))
                {
                    StartWallVault(sim, caster, nextB, wallPos, nextPerchPos, nextPerchHeight, nextIsWallCling, nextPerchNormal);
                    handled = true;
                    return true;
                }
                DropAndCancel(sim, caster, movePoint: Simulation.IsFinite(target.Point) ? target.Point : (Vector2?)null);
                handled = true;
                return true;
            }
            handled = false;
            return false;
        }

        void StartWallVault(
            Simulation sim,
            Unit caster,
            MapBuildingDef nextB,
            Vector2 wallPos,
            Vector2 nextPerchPos,
            float targetHeight,
            bool isWallCling,
            Vector2 perchNormal)
        {
            Vector2 fallback = FallbackGroundPos;
            Vector2 exitAnchor = isWallCling ? nextPerchPos : PerchPos;
            if (nextB.TryFindNearestExit(exitAnchor, out var exitPos, out _))
                fallback = sim.SettleOnNav(exitPos);

            var dir = Simulation.SafeDirection(PerchPos, nextPerchPos, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;

            StartPos = PerchPos;
            StartHeight = CasterHeight;
            PerchPos = nextPerchPos;
            PerchHeight = targetHeight;
            PerchBuildingId = nextB.Id;
            PerchIsWallCling = isWallCling;
            PerchNormal = perchNormal;
            CurrentWallKickNormal = Vector2.Zero;
            FallbackGroundPos = fallback;
            SegmentFromPos = StartPos;
            SegmentToPos = nextPerchPos;
            SegmentFromHeight = StartHeight;
            SegmentToHeight = targetHeight;
            float vaultHoriz = Vector2.Distance(StartPos, nextPerchPos);
            float vaultVert = MathF.Abs(targetHeight - StartHeight);
            float vaultDist3D = MathF.Sqrt(vaultHoriz * vaultHoriz + vaultVert * vaultVert);
            SegmentDuration = Math.Clamp(vaultDist3D / 2400f, VaultDuration, Math.Max(VaultDuration, 0.50f));
            SegmentElapsed = 0f;
            VaultsUsed++;
            Phase = NanayaFPhase.Vaulting;
            Timer = 0f;
            nodes.Clear();

            EmitCue(sim, caster, CueVault, StartPos);
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (Phase != NanayaFPhase.Planning) return false;
            if (order.Kind == OrderKind.Stop)
            {
                DropAndCancel(sim, caster, movePoint: null);
                return true;
            }
            if (order.Kind == OrderKind.Move)
            {
                DropAndCancel(sim, caster, movePoint: Simulation.IsFinite(order.Point) ? order.Point : (Vector2?)null);
                return true;
            }
            return false;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Phase != NanayaFPhase.None) return;
            if (!TryResolveClimbBuilding(sim, caster, target, out var b, out var wallPos, out var perchPos,
                out float targetHeight, out bool isWallCling, out var perchNormal))
                return;

            byte heroZone = sim.Nav != null && sim.Nav.IsLoaded
                ? sim.Nav.ZoneId(caster.Position.X, caster.Position.Y)
                : MapNavGrid.ZoneOutside;
            if (heroZone == MapNavGrid.ZoneOutside) heroZone = b.Zone;

            Vector2 fallback = caster.Position;
            Vector2 exitAnchor = isWallCling ? perchPos : caster.Position;
            if (b.TryFindNearestExit(exitAnchor, out var exitPos, out _))
                fallback = sim.SettleOnNav(exitPos);
            else
                fallback = sim.SettleOnNav(caster.Position);

            var dir = Simulation.SafeDirection(caster.Position, perchPos, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            caster.MoveTarget = null;
            caster.Knockback = null;
            caster.ClearPendingCast();
            caster.ClearPendingItem();

            Phase = NanayaFPhase.Climbing;
            Timer = 0f;
            StartPos = caster.Position;
            StartHeight = sim.UnitHeight(caster);
            PerchPos = perchPos;
            PerchHeight = targetHeight;
            PerchBuildingId = b.Id;
            PerchIsWallCling = isWallCling;
            PerchNormal = perchNormal;
            CurrentWallKickNormal = Vector2.Zero;
            StartZone = heroZone;
            FallbackGroundPos = fallback;
            CasterHeight = StartHeight;
            CurrentSegment = 0;
            BouncesCompleted = 0;
            VaultsUsed = 0;
            SegmentFromPos = StartPos;
            SegmentToPos = perchPos;
            SegmentFromHeight = StartHeight;
            SegmentToHeight = targetHeight;
            float climbHoriz = Vector2.Distance(StartPos, perchPos);
            float climbVert = MathF.Abs(targetHeight - StartHeight);
            float climbDist3D = MathF.Sqrt(climbHoriz * climbHoriz + climbVert * climbVert);
            SegmentDuration = Math.Clamp(climbDist3D / 2200f, ClimbDuration, Math.Max(ClimbDuration, 0.44f));
            SegmentElapsed = 0f;
            nodes.Clear();
            hitUnitIds.Clear();
            hitUnitCounts.Clear();
            ClearLastStrike();

            EmitCue(sim, caster, CueClimb, wallPos);
        }

        internal bool AddRouteNode(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsStunned) return false;
            if (Phase != NanayaFPhase.Planning || HasGroundEnd || nodes.Count == 0 || nodes.Count >= MaxTotalNodes)
                return false;
            if (!Simulation.IsFinite(target.Point)) return false;

            var origin = LastNodePos;
            int lastBId = LastBuildingId;
            bool unpacked = BuildingSurfacePacking.TryUnpack(
                target, out float unpackedH, out bool unpackedCling, out var unpackedNormal, out bool hasNormal);
            bool exactWallSurface = target.IsVector && unpacked && unpackedCling;

            MapBuildingDef b = null;
            bool foundBuilding = false;
            if (WallBouncesPlanned < MaxWallBounces && sim.Nav != null && sim.Nav.IsLoaded)
            {
                if (exactWallSurface)
                {
                    Vector2 probe = hasNormal ? target.Point - unpackedNormal * 90f : target.Point;
                    foundBuilding = sim.Nav.TryFindBuildingAtOrNear(probe, MaxSurfaceSnapRadius, out b)
                        || sim.Nav.TryFindBuildingAtOrNear(target.Point, MaxSurfaceSnapRadius, out b);
                }
                else
                {
                    foundBuilding = sim.Nav.TryFindBuildingAtOrNear(target.Point, BuildingSnapRadius, out b);
                }
            }

            if (foundBuilding && b != null && (StartZone == MapNavGrid.ZoneOutside || b.Zone == StartZone))
            {
                if (b.Id == lastBId) return false;

                float cellHalf = sim.Nav.Cell * 0.5f;
                float d2 = b.DistanceToEdgeSq(origin, cellHalf, out var wallFromOrigin);
                if (d2 > BounceRange * BounceRange) return false;

                Vector2 wallPos;
                float wallH;
                Vector2 wallNormal;

                if (exactWallSurface && IsValidSurfacePointForBuilding(b, target.Point, origin, BounceRange))
                {
                    wallPos = target.Point;
                    if (Vector2.DistanceSquared(origin, wallPos) < MinSegmentLength * MinSegmentLength)
                        return false;
                    wallH = Math.Clamp(unpackedH, MinWallKickHeight, MaxWallKickHeight);
                    wallNormal = hasNormal
                        ? NormalizeOrFallback(unpackedNormal, b, wallPos, origin)
                        : ComputeFallbackOutwardNormal(b, wallPos, origin);
                }
                else
                {
                    // Blend toward the clicked spot on the building's exterior so the player can choose which corner to kick.
                    b.DistanceToEdgeSq(target.Point, cellHalf, out var wallFromClick);
                    wallPos = Vector2.DistanceSquared(origin, wallFromClick) <= BounceRange * BounceRange
                        ? wallFromClick
                        : wallFromOrigin;

                    if (Vector2.DistanceSquared(origin, wallPos) < MinSegmentLength * MinSegmentLength)
                    {
                        if (Vector2.DistanceSquared(origin, wallFromOrigin) < MinSegmentLength * MinSegmentLength)
                            return false;
                        wallPos = wallFromOrigin;
                    }

                    wallH = unpacked
                        ? Math.Clamp(unpackedH, MinWallKickHeight, MaxWallKickHeight)
                        : DefaultWallKickHeight;
                    wallNormal = ComputeFallbackOutwardNormal(b, wallPos, origin);
                    // Stand cleanly outside the facade rather than clipping into the building mesh on wall-kick.
                    wallPos += wallNormal * FallbackWallStandOff;
                }

                nodes.Add(new NanayaFNode
                {
                    Pos = wallPos,
                    Height = wallH,
                    BuildingId = b.Id,
                    IsWall = true,
                    IsWallCling = true,
                    Normal = wallNormal,
                });

                var dir = Simulation.SafeDirection(origin, wallPos, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);
                // Keep a short planning grace window so rapid multi-bounce Q chains are not cut off mid-click.
                if (PlanDuration > 1.25f)
                    Timer = Math.Min(Timer, PlanDuration - 1.25f);
                EmitCue(sim, caster, CuePlanNode, wallPos);
                return true;
            }

            // Ground landing point closes the planned chain.
            if (!TryResolveGroundLanding(sim, origin, target.Point, out var landPos))
                return false;

            nodes.Add(new NanayaFNode
            {
                Pos = landPos,
                Height = 0f,
                BuildingId = -1,
                IsWall = false,
                IsWallCling = false,
                Normal = Vector2.Zero,
            });

            var landDir = Simulation.SafeDirection(origin, landPos, caster.Facing, out _);
            Simulation.Face(caster, landDir, instant: true);
            EmitCue(sim, caster, CuePlanNode, landPos);
            return true;
        }

        internal bool LaunchFromOrder(Simulation sim, Unit caster, CastTarget target)
        {
            if (sim == null || caster == null || !caster.IsAlive || caster.IsStunned) return false;
            if (Phase != NanayaFPhase.Planning || nodes.Count == 0) return false;

            if (!HasGroundEnd)
            {
                var origin = LastNodePos;
                Vector2 aimPt = Simulation.IsFinite(target.Point) ? target.Point : FallbackGroundPos;
                if (!TryResolveGroundLanding(sim, origin, aimPt, out var landPos))
                {
                    landPos = ResolveFallbackExitForNode(sim, nodes[nodes.Count - 1]);
                }
                nodes.Add(new NanayaFNode
                {
                    Pos = landPos,
                    Height = 0f,
                    BuildingId = -1,
                    IsWall = false,
                });
            }

            if (nodes.Count < 2)
            {
                DropAndCancel(sim, caster, movePoint: null);
                return false;
            }

            LaunchChain(sim, caster);
            return true;
        }

        void LaunchChain(Simulation sim, Unit caster)
        {
            ApplyCooldownSeconds(sim, caster, Cooldown);
            CurrentSegment = 0;
            BouncesCompleted = 0;
            hitUnitIds.Clear();
            hitUnitCounts.Clear();
            StartCurrentSegmentDash(sim, caster);
        }

        void StartCurrentSegmentDash(Simulation sim, Unit caster)
        {
            while (CurrentSegment + 1 < nodes.Count)
            {
                var fromNode = nodes[CurrentSegment];
                var toNode = nodes[CurrentSegment + 1];
                bool isFinal = CurrentSegment + 1 == nodes.Count - 1 || !toNode.IsWall;
                HomingTargetId = -1;
                SegmentHitCountered = false;

                if (isFinal && HomingCorridorRadius > 1f)
                {
                    var homingTarget = FindHomingTarget(sim, caster, caster.Position, toNode.Pos);
                    if (homingTarget != null)
                    {
                        HomingTargetId = homingTarget.Id;
                        // Steer straight at the victim's body (not 210u past them) so Nanaya never skims past their side.
                        toNode.Pos = homingTarget.Position;
                        nodes[CurrentSegment + 1] = toNode;
                    }
                }
                else if (!isFinal)
                {
                    // Two-beat pinball bounce: if an enemy stands in the street corridor between Wall A and Wall B,
                    // plunge directly ONTO the enemy's body (top-to-bottom) and ricochet up onto Wall B on contact!
                    var bounceTarget = FindBounceStrikeTarget(sim, caster, caster.Position, toNode.Pos);
                    if (bounceTarget != null)
                    {
                        StartBounceStrikePlunge(sim, caster, fromNode.Height, bounceTarget);
                        return;
                    }
                }

                float dist = Vector2.Distance(caster.Position, toNode.Pos);
                if (dist < 10f)
                {
                    caster.Position = toNode.Pos;
                    if (toNode.IsWall && CurrentSegment + 2 < nodes.Count)
                    {
                        BouncesCompleted++;
                        CurrentSegment++;
                        continue;
                    }
                    FinishChainLanding(sim, caster);
                    return;
                }

                float speed = Math.Max(400f, isFinal
                    ? EffectiveFinalDiveSpeed(caster, BouncesCompleted)
                    : EffectiveSegmentSpeed(caster, BouncesCompleted));
                float rawDuration = Math.Max(Simulation.TickDt, dist / speed);
                float accelDur = Math.Min(0.08f, rawDuration * 0.28f);
                const float accelStart = 0.50f;
                float extraRampTime = 0.5f * (1f - accelStart) * accelDur;
                float totalDuration = rawDuration + extraRampTime;

                var dash = DashParams.Default(isFinal ? FinalHitRadius : DashHitRadius);
                dash.ForwardRadius = isFinal ? FinalForwardRadius : DashHitForwardRadius;
                dash.CollisionRadius = CollisionRadius;
                dash.Level = EffectiveCombatLevel(caster);
                dash.FrontOnly = !isFinal;
                dash.Duration = totalDuration + Simulation.TickDt * 3f + (HomingTargetId >= 0 ? 0.30f : 0f);
                dash.AccelerationDuration = accelDur;
                dash.AccelerationStart = accelStart;
                dash.StopOnHit = false;
                dash.TerrainMode = isFinal ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.PassThrough;

                var dir = Simulation.SafeDirection(caster.Position, toNode.Pos, caster.Facing, out _);
                Simulation.Face(caster, dir, instant: true);

                Phase = NanayaFPhase.Dashing;
                Timer = 0f;
                CurrentWallKickNormal = Vector2.Zero;
                SegmentFromPos = caster.Position;
                SegmentToPos = toNode.Pos;
                SegmentFromHeight = fromNode.Height;
                SegmentToHeight = toNode.Height;
                SegmentDuration = totalDuration;
                SegmentElapsed = 0f;
                CurrentSegmentToWall = toNode.IsWall && !isFinal;
                IsCurrentSegmentFinal = isFinal;
                IsCurrentSegmentStrikePlunge = isFinal;
                CasterHeight = fromNode.Height;

                sim.StartDash(caster, this, toNode.Pos, speed, dash);
                EmitCue(sim, caster, CueDashSegment, caster.Position);
                return;
            }

            FinishChainLanding(sim, caster);
        }

        void StartBounceStrikePlunge(Simulation sim, Unit caster, float fromHeight, Unit bounceTarget)
        {
            var dest = bounceTarget.Position;
            float dist = Math.Max(12f, Vector2.Distance(caster.Position, dest));
            float speed = Math.Max(500f, EffectiveSegmentSpeed(caster, BouncesCompleted) * 1.12f);
            float rawDuration = Math.Max(Simulation.TickDt, dist / speed);
            float accelDur = Math.Min(0.06f, rawDuration * 0.24f);
            const float accelStart = 0.55f;
            float totalDuration = rawDuration + 0.5f * (1f - accelStart) * accelDur;

            var dash = DashParams.Default(DashHitRadius);
            dash.ForwardRadius = DashHitForwardRadius;
            dash.CollisionRadius = CollisionRadius;
            dash.Level = EffectiveCombatLevel(caster);
            dash.FrontOnly = true;
            dash.Duration = totalDuration + Simulation.TickDt * 3f + 0.25f;
            dash.AccelerationDuration = accelDur;
            dash.AccelerationStart = accelStart;
            dash.StopOnHit = true;
            dash.TerrainMode = DashTerrainMode.PassThrough;

            var dir = Simulation.SafeDirection(caster.Position, dest, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            Phase = NanayaFPhase.Dashing;
            Timer = 0f;
            CurrentWallKickNormal = Vector2.Zero;
            SegmentFromPos = caster.Position;
            SegmentToPos = dest;
            SegmentFromHeight = fromHeight;
            SegmentToHeight = 0f;
            SegmentDuration = totalDuration;
            SegmentElapsed = 0f;
            CurrentSegmentToWall = false;
            IsCurrentSegmentFinal = false;
            IsCurrentSegmentStrikePlunge = true;
            SegmentHitCountered = false;
            HomingTargetId = bounceTarget.Id;
            CasterHeight = fromHeight;

            sim.StartDash(caster, this, dest, speed, dash);
            EmitCue(sim, caster, CueDashSegment, caster.Position);
        }

        void StartReboundToWallDash(Simulation sim, Unit caster)
        {
            int nextIdx = CurrentSegment + 1;
            if (nextIdx >= nodes.Count)
            {
                FinishChainLanding(sim, caster);
                return;
            }

            var toNode = nodes[nextIdx];
            float dist = Vector2.Distance(caster.Position, toNode.Pos);
            if (dist < 10f)
            {
                EnterWallKickOrFinish(sim, caster);
                return;
            }

            float speed = Math.Max(500f, EffectiveSegmentSpeed(caster, BouncesCompleted) * 1.24f);
            float totalDuration = Math.Max(Simulation.TickDt, dist / speed);

            var dash = DashParams.Default(DashHitRadius);
            dash.CollisionRadius = CollisionRadius;
            dash.Level = EffectiveCombatLevel(caster);
            dash.Duration = totalDuration + Simulation.TickDt * 3f;
            dash.NoUnitHits = true;
            dash.StopOnHit = false;
            dash.TerrainMode = DashTerrainMode.PassThrough;

            var dir = Simulation.SafeDirection(caster.Position, toNode.Pos, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);

            Phase = NanayaFPhase.Dashing;
            Timer = 0f;
            CurrentWallKickNormal = Vector2.Zero;
            SegmentFromPos = caster.Position;
            SegmentToPos = toNode.Pos;
            SegmentFromHeight = Math.Max(0f, CasterHeight);
            SegmentToHeight = toNode.Height;
            SegmentDuration = totalDuration;
            SegmentElapsed = 0f;
            CurrentSegmentToWall = toNode.IsWall;
            IsCurrentSegmentFinal = false;
            IsCurrentSegmentStrikePlunge = false;
            SegmentHitCountered = false;
            HomingTargetId = -1;

            sim.StartDash(caster, this, toNode.Pos, speed, dash);
            if (caster.Dash == null)
                AbortToGround(sim, caster, applyCancelCd: false);
        }

        void FinishChainLanding(Simulation sim, Unit caster)
        {
            if (sim != null && caster != null && caster.IsAlive)
            {
                caster.Position = sim.SettleOnNav(caster.Position);
                caster.MoveTarget = null;
                if (PostLandLock > 0f)
                    caster.LockRemaining = Math.Max(caster.LockRemaining, PostLandLock);
                EmitCue(sim, caster, CueLandFinish, caster.Position);
            }
            ResetState();
        }

        internal void CancelForFollowUp(Simulation sim, Unit caster, bool applyCancelCooldown)
        {
            if (Phase == NanayaFPhase.None) return;
            if (applyCancelCooldown && sim != null && caster != null && CooldownRemaining <= 1e-4f)
                ApplyCooldownSeconds(sim, caster, CancelCooldown);
            ResetState();
        }

        void DropAndCancel(Simulation sim, Unit caster, Vector2? movePoint)
        {
            if (Phase == NanayaFPhase.None) return;

            Vector2 dropPos = FallbackGroundPos;
            if (sim?.Nav != null && sim.Nav.IsLoaded)
            {
                var b = sim.Nav.GetBuilding(PerchBuildingId);
                Vector2 prefer = movePoint ?? FallbackGroundPos;
                if (b != null && b.TryFindNearestExit(prefer, out var exitPos, out _))
                    dropPos = sim.SettleOnNav(exitPos);
                else
                    dropPos = sim.SettleOnNav(FallbackGroundPos);
            }

            if (caster != null && caster.IsAlive)
            {
                caster.Position = dropPos;
                caster.MoveTarget = null;
                caster.Knockback = null;
                if (movePoint.HasValue)
                {
                    var dir = Simulation.SafeDirection(dropPos, movePoint.Value, caster.Facing, out _);
                    Simulation.Face(caster, dir, instant: true);
                }
                EmitCue(sim, caster, CueCancelDrop, dropPos);
            }

            ApplyCooldownSeconds(sim, caster, CancelCooldown);
            ResetState();
        }

        void AbortToGround(Simulation sim, Unit caster, bool applyCancelCd)
        {
            if (Phase == NanayaFPhase.None) return;

            if (sim != null && caster != null && caster.IsAlive)
            {
                Vector2 settled = caster.Position;
                if (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(settled.X, settled.Y))
                    settled = sim.SettleOnNav(FallbackGroundPos);
                else
                    settled = sim.SettleOnNav(settled);
                caster.Position = settled;
                caster.MoveTarget = null;
            }

            if (applyCancelCd)
                ApplyCooldownSeconds(sim, caster, CancelCooldown);

            ResetState();
        }

        void ApplyCooldownSeconds(Simulation sim, Unit caster, float seconds)
        {
            if (caster == null) return;
            CooldownRemaining = sim != null && sim.Wtf ? 0f : Math.Max(0f, seconds * caster.CooldownMultiplier);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Phase == NanayaFPhase.None) return;

            if (caster == null || !caster.IsAlive)
            {
                ResetState();
                return;
            }

            if (caster.IsStunned)
            {
                bool preLaunch = Phase == NanayaFPhase.Climbing || Phase == NanayaFPhase.Planning || Phase == NanayaFPhase.Vaulting;
                AbortToGround(sim, caster, applyCancelCd: preLaunch);
                return;
            }

            switch (Phase)
            {
                case NanayaFPhase.Climbing:
                    StepClimbing(sim, caster, dt);
                    break;
                case NanayaFPhase.Vaulting:
                    StepVaulting(sim, caster, dt);
                    break;
                case NanayaFPhase.Planning:
                    StepPlanning(sim, caster, dt);
                    break;
                case NanayaFPhase.Dashing:
                    StepDashing(sim, caster, dt);
                    break;
                case NanayaFPhase.WallKickPause:
                    StepWallKickPause(sim, caster, dt);
                    break;
            }
        }

        void StepVaulting(Simulation sim, Unit caster, float dt)
        {
            if (caster.IsRooted)
            {
                AbortToGround(sim, caster, applyCancelCd: true);
                return;
            }

            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, SegmentDuration > 1e-4f ? SegmentDuration : VaultDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            float easeOut = 1f - (1f - u) * (1f - u);
            float smooth = u * u * (3f - 2f * u);
            float moveT = 0.55f * easeOut + 0.45f * smooth;
            caster.Position = Vector2.Lerp(StartPos, PerchPos, moveT);
            float baseH = StartHeight + (PerchHeight - StartHeight) * moveT;
            float peakClearance = Math.Max(StartHeight, PerchHeight) + VaultArcHeight;
            float arcLift = Math.Max(VaultArcHeight, peakClearance - (StartHeight + PerchHeight) * 0.5f);
            CasterHeight = baseH + 4f * arcLift * u * (1f - u);

            if (Timer >= dur - 1e-5f)
            {
                caster.Position = PerchPos;
                CasterHeight = PerchHeight;
                Phase = NanayaFPhase.Planning;
                Timer = 0f;
                if (PerchIsWallCling && PerchNormal.LengthSquared() > 1e-4f)
                    Simulation.Face(caster, PerchNormal, instant: true);
                nodes.Clear();
                nodes.Add(new NanayaFNode
                {
                    Pos = PerchPos,
                    Height = PerchHeight,
                    BuildingId = PerchBuildingId,
                    IsWall = true,
                    IsWallCling = PerchIsWallCling,
                    Normal = PerchNormal,
                });
                EmitCue(sim, caster, CuePerchReady, PerchPos);
            }
        }

        void StepClimbing(Simulation sim, Unit caster, float dt)
        {
            if (caster.IsRooted)
            {
                AbortToGround(sim, caster, applyCancelCd: true);
                return;
            }

            Timer += dt;
            float dur = Math.Max(Simulation.TickDt, SegmentDuration > 1e-4f ? SegmentDuration : ClimbDuration);
            float u = Math.Clamp(Timer / dur, 0f, 1f);
            float easeOut = 1f - (1f - u) * (1f - u);
            float smooth = u * u * (3f - 2f * u);
            float moveT = 0.55f * easeOut + 0.45f * smooth;
            caster.Position = Vector2.Lerp(StartPos, PerchPos, moveT);
            // Smooth parabolic vault arc rises cleanly over the roof edge / wall face before settling onto the perch.
            float arcBonus = 4f * (PerchIsWallCling ? 55f : 85f) * u * (1f - u);
            CasterHeight = StartHeight + (PerchHeight - StartHeight) * moveT + arcBonus;

            if (Timer >= dur - 1e-5f)
            {
                caster.Position = PerchPos;
                CasterHeight = PerchHeight;
                Phase = NanayaFPhase.Planning;
                Timer = 0f;
                if (PerchIsWallCling && PerchNormal.LengthSquared() > 1e-4f)
                    Simulation.Face(caster, PerchNormal, instant: true);
                nodes.Clear();
                nodes.Add(new NanayaFNode
                {
                    Pos = PerchPos,
                    Height = PerchHeight,
                    BuildingId = PerchBuildingId,
                    IsWall = true,
                    IsWallCling = PerchIsWallCling,
                    Normal = PerchNormal,
                });
                EmitCue(sim, caster, CuePerchReady, PerchPos);
            }
        }

        void StepPlanning(Simulation sim, Unit caster, float dt)
        {
            caster.Position = PerchPos;
            caster.MoveTarget = null;
            CasterHeight = PerchHeight;

            if (PlanDuration <= 0.01f)
            {
                Timer = 0f;
                return;
            }

            // Keep perch alive while casting or waiting for a roof-thrown NanayaR knife.
            bool throwingR = caster.Casting is NanayaR || NanayaR.Of(caster)?.Phase == NanayaRPhase.KnifeFlight;
            if (throwingR)
                return;

            Timer += dt;
            if (Timer < PlanDuration - 1e-5f)
                return;

            // Timer expired: launch planned chain if at least 1 target was added, otherwise drop safely.
            if (nodes.Count >= 2)
            {
                if (!HasGroundEnd)
                {
                    var landPos = ResolveFallbackExitForNode(sim, nodes[nodes.Count - 1]);
                    nodes.Add(new NanayaFNode
                    {
                        Pos = landPos,
                        Height = 0f,
                        BuildingId = -1,
                        IsWall = false,
                    });
                }
                LaunchChain(sim, caster);
            }
            else
            {
                DropAndCancel(sim, caster, movePoint: null);
            }
        }

        void StepDashing(Simulation sim, Unit caster, float dt)
        {
            if (caster.Dash == null || caster.Dash.AbilityIndex < 0
                || caster.Dash.AbilityIndex >= caster.abilities.Count
                || caster.abilities[caster.Dash.AbilityIndex] != this)
            {
                AbortToGround(sim, caster, applyCancelCd: false);
                return;
            }

            SegmentElapsed = Math.Min(SegmentDuration, SegmentElapsed + dt);

            // Live homing steering on both final F-W dives and mid-chain Wall->Enemy strike plunges (zero side-skim!).
            if (IsCurrentSegmentStrikePlunge && !caster.Dash.Parried && HomingCorridorRadius > 1f)
            {
                if (IsCurrentSegmentFinal && HomingTargetId < 0)
                {
                    var opportunistic = FindHomingTarget(sim, caster, caster.Position, SegmentToPos);
                    if (opportunistic != null)
                        HomingTargetId = opportunistic.Id;
                }

                if (HomingTargetId >= 0)
                {
                    var target = sim.GetUnit(HomingTargetId);
                    float maxTrack = (IsCurrentSegmentFinal ? FinalDiveRange : BounceRange) + 350f;
                    if (target != null
                        && IsValidHomingCandidate(sim, caster, target)
                        && Vector2.DistanceSquared(SegmentFromPos, target.Position) <= maxTrack * maxTrack)
                    {
                        var dirToTarget = Simulation.SafeDirection(caster.Position, target.Position, caster.Facing, out double rawDistToTarget);
                        float distToTarget = (float)rawDistToTarget;
                        if (distToTarget > 8f)
                        {
                            var newDest = target.Position;
                            SegmentToPos = newDest;
                            if (IsCurrentSegmentFinal && nodes.Count > 0 && !nodes[nodes.Count - 1].IsWall)
                            {
                                var last = nodes[nodes.Count - 1];
                                last.Pos = newDest;
                                nodes[nodes.Count - 1] = last;
                            }
                            float speed = Math.Max(400f, caster.Dash.Speed);
                            float remTime = distToTarget / speed;
                            float cappedMinDur = Math.Min(1.6f, caster.Dash.Elapsed + remTime + Simulation.TickDt * 3f);
                            caster.Dash.RefreshLinear(newDest, cappedMinDur, clearArrived: false);
                            SegmentDuration = Math.Max(SegmentElapsed + Simulation.TickDt, SegmentElapsed + remTime);
                            Simulation.Face(caster, dirToTarget, instant: true);
                        }
                    }
                    else
                    {
                        HomingTargetId = -1;
                    }
                }
            }

            UpdateDashHeight(caster);
        }

        internal override void FollowAfterDashes(Simulation sim, Unit caster)
        {
            if (Phase == NanayaFPhase.Dashing && caster != null && caster.IsAlive)
                UpdateDashHeight(caster);
        }

        void UpdateDashHeight(Unit caster)
        {
            var segDelta = SegmentToPos - SegmentFromPos;
            float segLenSq = segDelta.LengthSquared();
            float u;
            if (segLenSq > 1e-2f)
            {
                float proj = Vector2.Dot(caster.Position - SegmentFromPos, segDelta) / segLenSq;
                u = Math.Clamp(proj, 0f, 1f);
            }
            else
            {
                u = SegmentDuration > 1e-4f ? Math.Clamp(SegmentElapsed / SegmentDuration, 0f, 1f) : 1f;
            }

            if (CurrentSegmentToWall)
            {
                if (SegmentFromHeight < 65f)
                {
                    // Explosive upward spring rebound from a struck enemy on the street straight up onto the next wall!
                    float easeOut = 1f - (1f - u) * (1f - u);
                    float springArc = 4f * 45f * u * (1f - u);
                    CasterHeight = Math.Max(0f, SegmentFromHeight + (SegmentToHeight - SegmentFromHeight) * easeOut + springArc);
                }
                else
                {
                    float lerpH = SegmentFromHeight + (SegmentToHeight - SegmentFromHeight) * u;
                    float dip = 4f * u * (1f - u) * 0.80f;
                    CasterHeight = lerpH * (1f - dip) + StreetSwoopHeight * dip;
                }
            }
            else
            {
                // Smooth top-to-bottom plunge from elevated wall straight down to street level by contact (~85% of distance).
                float uPlunge = Math.Clamp(u / 0.85f, 0f, 1f);
                float smooth = uPlunge * uPlunge * (3f - 2f * uPlunge);
                CasterHeight = Math.Max(0f, SegmentFromHeight * (1f - smooth));
            }
        }

        void StepWallKickPause(Simulation sim, Unit caster, float dt)
        {
            if (caster.IsRooted)
            {
                AbortToGround(sim, caster, applyCancelCd: false);
                return;
            }

            Timer += dt;
            if (Timer < WallKickPauseDuration - 1e-5f)
                return;

            CurrentSegment++;
            StartCurrentSegmentDash(sim, caster);
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (caster == null || target == null) return 0f;
            int prior = GetHitCount(target.Id);
            float scale = prior > 0 ? MathF.Pow(RepeatHitDamageScale, prior) : 1f;
            float rawBase = IsCurrentSegmentFinal
                ? RawFinalDiveDamage(caster, BouncesCompleted)
                : RawSegmentDamage(caster, BouncesCompleted);
            return sim.EstimateHitDamage(caster, target, rawBase * scale, magical: false);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || caster == null || target == null) return;
            bool isFinal = IsCurrentSegmentFinal;
            int prior = GetHitCount(target.Id);
            float scale = prior > 0 ? MathF.Pow(RepeatHitDamageScale, prior) : 1f;
            float raw = (isFinal ? RawFinalDiveDamage(caster, BouncesCompleted) : RawSegmentDamage(caster, BouncesCompleted)) * scale;
            IncrementHitCount(target.Id);

            float stun = isFinal ? FinalStunDuration : PassStunDuration;
            bool countered = false;
            if (sim.IsAuthority)
            {
                float dealt = sim.ApplyDamage(caster, target, raw);
                countered = sim.WasHitCountered(caster, target, dealt);
                if (!countered && target.IsAlive && stun > 0f)
                    sim.ApplyModifier<StunModifier>(target, caster, stun);
            }

            if (!isFinal)
            {
                var plungeDir = Simulation.SafeDirection(SegmentFromPos, target.Position, caster.Facing, out _);
                Simulation.Face(caster, plungeDir, instant: true);
                RecordLastStrike(SegmentFromPos, SegmentFromHeight, target.Position, plungeDir, CasterHeight, BouncesCompleted, isFinal: false);
                SegmentHitCountered = countered;
                if (IsCurrentSegmentStrikePlunge && !countered)
                    CasterHeight = 0f;

                // When plunging directly onto a bounce target (StopOnHit), also cleave tight-stacked enemies at impact.
                if (IsCurrentSegmentStrikePlunge && !countered)
                {
                    var segUnits = sim.Units;
                    for (int i = 0; i < segUnits.Count; i++)
                    {
                        var other = segUnits[i];
                        if (other == target || !sim.CanHitEnemy(caster, other, isDirect: false)) continue;
                        if (Vector2.Distance(target.Position, other.Position) > DashHitRadius + other.ExtraHullRadius) continue;
                        int oPrior = GetHitCount(other.Id);
                        float oScale = oPrior > 0 ? MathF.Pow(RepeatHitDamageScale, oPrior) : 1f;
                        float oRaw = RawSegmentDamage(caster, BouncesCompleted) * oScale;
                        IncrementHitCount(other.Id);
                        bool oCountered = false;
                        if (sim.IsAuthority)
                        {
                            float dealt = sim.ApplyDamage(caster, other, oRaw);
                            oCountered = sim.WasHitCountered(caster, other, dealt);
                            if (!oCountered && other.IsAlive && stun > 0f)
                                sim.ApplyModifier<StunModifier>(other, caster, stun);
                        }
                    }
                }

                EmitCue(sim, caster, CueSegmentHit, target.Position);
                return;
            }

            // Tohno-R-style instant flash-through strike on F-W contact: slice through immediately without flying over the victim.
            var dir = Simulation.SafeDirection(SegmentFromPos, target.Position, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            RecordLastStrike(SegmentFromPos, SegmentFromHeight, target.Position, dir, CasterHeight, BouncesCompleted, isFinal: true);

            // Cleave any tight-stacked secondary enemy right next to the primary impact point.
            var units = sim.Units;
            float cleaveR = FinalHitRadius;
            int cleaveLvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int cleaveClampDelta);
            for (int i = 0; i < units.Count; i++)
            {
                var other = units[i];
                if (other == target || !sim.CanHitEnemy(caster, other, isDirect: false)) continue;
                if (Vector2.Distance(target.Position, other.Position) > cleaveR + other.ExtraHullRadius) continue;
                int otherPrior = GetHitCount(other.Id);
                float otherScale = otherPrior > 0 ? MathF.Pow(RepeatHitDamageScale, otherPrior) : 1f;
                float otherRaw = RawFinalDiveDamage(caster, BouncesCompleted) * otherScale;
                var otherDir = Simulation.SafeDirection(target.Position, other.Position, dir, out _);
                var def = sim.ResolveDefense(other, cleaveLvl, otherDir, caster.Position, canParry: false, out _, other.Position,
                    blockedDamage: sim.EstimateHitDamage(caster, other, otherRaw, magical: false),
                    attackerAbility: this, attacker: caster, attackLevelClampDelta: cleaveClampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;
                IncrementHitCount(other.Id);
                bool otherCountered = false;
                if (sim.IsAuthority)
                {
                    float dealt = sim.ApplyDamage(caster, other, otherRaw, isDirect: false);
                    otherCountered = sim.WasHitCountered(caster, other, dealt);
                    if (!otherCountered && other.IsAlive && stun > 0f)
                        sim.ApplyModifier<StunModifier>(other, caster, stun, isDirect: false);
                }
            }

            if (caster.IsAlive && !caster.IsStunned && !countered)
            {
                var oldPos = caster.Position;
                var landPos = ResolvePostHitLanding(sim, target.Position, dir);
                caster.Position = landPos;
                caster.MoveTarget = null;
                CasterHeight = 0f;
                sim.RecordBlink(caster, oldPos);
                if (PostLandLock > 0f)
                    caster.LockRemaining = Math.Max(caster.LockRemaining, PostLandLock);
            }
            else if (caster.IsAlive)
            {
                caster.Position = sim.SettleOnNav(caster.Position);
                CasterHeight = 0f;
            }

            EmitCue(sim, caster, CueFinalStrike, target.Position);
            caster.Dash = null;
            ResetState();
        }

        bool IsValidHomingCandidate(Simulation sim, Unit caster, Unit candidate)
        {
            if (candidate == null || candidate.Kind == UnitKind.Ward || candidate.Kind == UnitKind.Summon)
                return false;
            if (!sim.CanHitEnemy(caster, candidate, isDirect: false))
                return false;
            if (!sim.IsVisibleTo(candidate, caster) || sim.IsCamouflagedFrom(candidate, caster))
                return false;
            if (StartZone != MapNavGrid.ZoneOutside && sim.Nav != null && sim.Nav.IsLoaded
                && sim.Nav.ZoneId(candidate.Position.X, candidate.Position.Y) != StartZone)
                return false;
            return true;
        }

        Unit FindBounceStrikeTarget(Simulation sim, Unit caster, Vector2 fromPos, Vector2 toWallPos)
        {
            if (sim == null || caster == null) return null;
            var segDelta = toWallPos - fromPos;
            float segLen = segDelta.Length();
            if (segLen < 120f) return null;
            var segDir = segDelta / segLen;
            float corridor = Math.Max(DashHitRadius + 105f, HomingCorridorRadius);
            float maxCorridorSq = corridor * corridor;

            Unit best = null;
            bool bestIsHero = false;
            float bestPerpSq = float.MaxValue;
            float bestAlong = float.MaxValue;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidHomingCandidate(sim, caster, u)) continue;
                var rel = u.Position - fromPos;
                float along = Vector2.Dot(rel, segDir);
                if (along < 0f || along > segLen) continue;
                if (rel.LengthSquared() < 40f * 40f) continue;

                var closest = fromPos + segDir * along;
                float perpSq = Vector2.DistanceSquared(u.Position, closest);
                if (perpSq > maxCorridorSq) continue;

                bool isHero = u.Kind == UnitKind.Hero;
                bool better = best == null
                    || (isHero && !bestIsHero)
                    || (isHero == bestIsHero && (perpSq < bestPerpSq - 25f || (MathF.Abs(perpSq - bestPerpSq) <= 25f && along < bestAlong)));
                if (better)
                {
                    best = u;
                    bestIsHero = isHero;
                    bestPerpSq = perpSq;
                    bestAlong = along;
                }
            }
            return best;
        }

        Unit FindHomingTarget(Simulation sim, Unit caster, Vector2 fromPos, Vector2 aimedPos)
        {
            if (sim == null || caster == null || HomingCorridorRadius <= 1f) return null;
            var segDelta = aimedPos - fromPos;
            float segLen = segDelta.Length();
            var segDir = segLen > 1e-4f ? segDelta / segLen : Simulation.SafeForward(caster);
            float maxDiveRange = FinalDiveRange + 180f;
            float rayLen = Math.Min(maxDiveRange, Math.Max(segLen, 180f) + HomingCorridorRadius);
            float maxCorridorSq = HomingCorridorRadius * HomingCorridorRadius;
            float maxRangeSq = maxDiveRange * maxDiveRange;

            Unit best = null;
            bool bestIsHero = false;
            float bestScoreSq = float.MaxValue;
            float bestAlong = float.MaxValue;

            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidHomingCandidate(sim, caster, u)) continue;
                var rel = u.Position - fromPos;
                if (rel.LengthSquared() > maxRangeSq) continue;

                float along = Vector2.Dot(rel, segDir);
                float clampedAlong = Math.Clamp(along, 0f, rayLen);
                var closest = fromPos + segDir * clampedAlong;
                float perpSq = Vector2.DistanceSquared(u.Position, closest);
                float aimSq = Vector2.DistanceSquared(u.Position, aimedPos);
                bool inCorridor = along >= -60f && along <= rayLen && perpSq <= maxCorridorSq;
                bool nearCursor = aimSq <= maxCorridorSq;
                if (!inCorridor && !nearCursor) continue;

                float scoreSq = Math.Min(perpSq, aimSq);
                bool isHero = u.Kind == UnitKind.Hero;
                bool better = best == null
                    || (isHero && !bestIsHero)
                    || (isHero == bestIsHero && (scoreSq < bestScoreSq - 25f || (MathF.Abs(scoreSq - bestScoreSq) <= 25f && along < bestAlong)));
                if (better)
                {
                    best = u;
                    bestIsHero = isHero;
                    bestScoreSq = scoreSq;
                    bestAlong = along;
                }
            }
            return best;
        }

        Vector2 ResolvePostHitLanding(Simulation sim, Vector2 targetPos, Vector2 dir)
        {
            var resolved = targetPos + dir * PassThroughAfterHit;
            if (sim?.Nav != null && sim.Nav.IsLoaded)
            {
                if (sim.Nav.TryFindBuildingAtOrNear(resolved, maxDist: 0f, out var hitB)
                    && hitB.TryFindNearestExit(targetPos, out var exitPt, out _))
                {
                    resolved = exitPt;
                }
                resolved = sim.SettleOnNav(resolved);
            }
            return resolved;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Phase != NanayaFPhase.Dashing) return;

            if (IsCurrentSegmentStrikePlunge && !IsCurrentSegmentFinal)
            {
                bool parried = dash != null && dash.Parried;
                bool canRebound = !parried
                    && (reason == DashEnd.Hit || reason == DashEnd.Completed || reason == DashEnd.Duration)
                    && caster != null && caster.IsAlive && !caster.IsStunned && !caster.IsRooted && !SegmentHitCountered;
                if (!canRebound)
                {
                    AbortToGround(sim, caster, applyCancelCd: false);
                    return;
                }
                StartReboundToWallDash(sim, caster);
                return;
            }

            if ((dash != null && dash.Parried)
                || (reason != DashEnd.Completed && reason != DashEnd.Duration)
                || caster == null || !caster.IsAlive || caster.IsStunned)
            {
                AbortToGround(sim, caster, applyCancelCd: false);
                return;
            }

            EnterWallKickOrFinish(sim, caster);
        }

        void EnterWallKickOrFinish(Simulation sim, Unit caster)
        {
            int reachedIdx = CurrentSegment + 1;
            if (reachedIdx < nodes.Count && nodes[reachedIdx].IsWall && reachedIdx + 1 < nodes.Count)
            {
                var reached = nodes[reachedIdx];
                var next = nodes[reachedIdx + 1];
                caster.Position = reached.Pos;
                CasterHeight = reached.Height;
                BouncesCompleted++;

                // Refresh fallback ground exit to this newly reached building.
                FallbackGroundPos = ResolveFallbackExitForNode(sim, reached);

                var nextDir = Simulation.SafeDirection(reached.Pos, next.Pos, caster.Facing, out _);
                Simulation.Face(caster, nextDir, instant: true);

                CurrentWallKickNormal = reached.Normal.LengthSquared() > 1e-4f
                    ? Vector2.Normalize(reached.Normal)
                    : -nextDir;
                Phase = NanayaFPhase.WallKickPause;
                Timer = 0f;
                EmitCue(sim, caster, CueWallKick, reached.Pos);
                return;
            }

            FinishChainLanding(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (Phase == NanayaFPhase.None) return;
            bool preLaunch = Phase == NanayaFPhase.Climbing || Phase == NanayaFPhase.Planning || Phase == NanayaFPhase.Vaulting;
            if (caster?.Dash != null && caster.Dash.AbilityIndex >= 0
                && caster.Dash.AbilityIndex < caster.abilities.Count
                && caster.abilities[caster.Dash.AbilityIndex] == this)
            {
                sim?.EndDash(caster, DashEnd.Interrupted);
            }
            AbortToGround(sim, caster, applyCancelCd: preLaunch);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) { ResetState(); ClearLastStrike(); }
        internal override void OnRoundReset(Simulation sim, Unit caster) { ResetState(); ClearLastStrike(); }

        void RecordLastStrike(Vector2 fromPos, float fromH, Vector2 toPos, Vector2 dir, float casterH, int bounceIndex, bool isFinal)
        {
            LastStrikeFromPos = fromPos;
            LastStrikeFromHeight = fromH;
            LastStrikeToPos = toPos;
            LastStrikeDir = dir;
            LastStrikeCasterHeight = casterH;
            LastStrikeBounceIndex = bounceIndex;
            LastStrikeIsFinal = isFinal;
        }

        void ClearLastStrike()
        {
            LastStrikeFromPos = default;
            LastStrikeFromHeight = 0f;
            LastStrikeToPos = default;
            LastStrikeDir = default;
            LastStrikeCasterHeight = 0f;
            LastStrikeBounceIndex = 0;
            LastStrikeIsFinal = false;
        }

        void ResetState()
        {
            Phase = NanayaFPhase.None;
            Timer = 0f;
            StartPos = default;
            StartHeight = 0f;
            PerchPos = default;
            PerchHeight = 0f;
            PerchBuildingId = -1;
            PerchIsWallCling = false;
            PerchNormal = default;
            CurrentWallKickNormal = default;
            StartZone = MapNavGrid.ZoneOutside;
            FallbackGroundPos = default;
            CasterHeight = 0f;
            CurrentSegment = 0;
            BouncesCompleted = 0;
            VaultsUsed = 0;
            SegmentFromPos = default;
            SegmentToPos = default;
            SegmentFromHeight = 0f;
            SegmentToHeight = 0f;
            SegmentDuration = 0f;
            SegmentElapsed = 0f;
            CurrentSegmentToWall = false;
            IsCurrentSegmentFinal = false;
            IsCurrentSegmentStrikePlunge = false;
            SegmentHitCountered = false;
            HomingTargetId = -1;
            nodes.Clear();
            hitUnitIds.Clear();
            hitUnitCounts.Clear();
        }

        bool TryResolveClimbBuilding(
            Simulation sim,
            Unit caster,
            CastTarget target,
            out MapBuildingDef building,
            out Vector2 wallPos,
            out Vector2 perchPos,
            out float perchHeight,
            out bool isWallCling,
            out Vector2 perchNormal) =>
            TryResolveBuildingApproach(sim, caster, target, isVault: false,
                out building, out wallPos, out perchPos, out perchHeight, out isWallCling, out perchNormal);

        bool TryResolveVaultBuilding(
            Simulation sim,
            Unit caster,
            CastTarget target,
            out MapBuildingDef building,
            out Vector2 wallPos,
            out Vector2 perchPos,
            out float perchHeight,
            out bool isWallCling,
            out Vector2 perchNormal) =>
            TryResolveBuildingApproach(sim, caster, target, isVault: true,
                out building, out wallPos, out perchPos, out perchHeight, out isWallCling, out perchNormal);

        bool TryResolveBuildingApproach(
            Simulation sim,
            Unit caster,
            CastTarget target,
            bool isVault,
            out MapBuildingDef building,
            out Vector2 wallPos,
            out Vector2 perchPos,
            out float perchHeight,
            out bool isWallCling,
            out Vector2 perchNormal)
        {
            building = null;
            wallPos = default;
            perchPos = default;
            perchHeight = DefaultPerchHeight;
            isWallCling = false;
            perchNormal = Vector2.Zero;
            if (sim?.Nav == null || !sim.Nav.IsLoaded || caster == null || !Simulation.IsFinite(target.Point))
                return false;

            bool unpacked = BuildingSurfacePacking.TryUnpack(
                target, out float unpackedH, out bool unpackedCling, out var unpackedNormal, out bool hasNormal);
            bool exactSurface = target.IsVector && unpacked;

            MapBuildingDef b = null;
            bool found;
            if (exactSurface)
            {
                Vector2 probe = (unpackedCling && hasNormal) ? target.Point - unpackedNormal * 90f : target.Point;
                found = sim.Nav.TryFindBuildingAtOrNear(probe, MaxSurfaceSnapRadius, out b)
                    || sim.Nav.TryFindBuildingAtOrNear(target.Point, MaxSurfaceSnapRadius, out b);
            }
            else
            {
                found = sim.Nav.TryFindBuildingAtOrNear(target.Point, BuildingSnapRadius, out b);
            }
            if (!found || b == null)
                return false;
            if (isVault && b.Id == PerchBuildingId)
                return false;

            byte requiredZone = isVault ? StartZone : sim.Nav.ZoneId(caster.Position.X, caster.Position.Y);
            if (requiredZone != MapNavGrid.ZoneOutside && b.Zone != requiredZone)
                return false;

            Vector2 origin = isVault ? PerchPos : caster.Position;
            float maxRange = isVault ? VaultRange : ClimbRange;
            float cellHalf = sim.Nav.Cell * 0.5f;
            float d2 = b.DistanceToEdgeSq(origin, cellHalf, out var wallFromOrigin);
            if (d2 > maxRange * maxRange)
                return false;

            perchHeight = unpacked
                ? Math.Clamp(unpackedH, MinPerchHeight, MaxPerchHeight)
                : DefaultPerchHeight;

            if (exactSurface && IsValidSurfacePointForBuilding(b, target.Point, origin, maxRange))
            {
                perchPos = target.Point;
                isWallCling = unpackedCling;
                if (unpackedCling)
                {
                    perchNormal = hasNormal
                        ? NormalizeOrFallback(unpackedNormal, b, perchPos, origin)
                        : ComputeFallbackOutwardNormal(b, perchPos, origin);
                    wallPos = perchPos - perchNormal * FallbackWallStandOff;
                }
                else
                {
                    perchNormal = Vector2.Zero;
                    wallPos = perchPos;
                }
                building = b;
                return true;
            }

            // Fallback (pure Core tests / non-vector orders): roof perch inset onto building footprint.
            if (isVault)
            {
                b.DistanceToEdgeSq(target.Point, cellHalf, out var wallFromClick);
                wallPos = Vector2.DistanceSquared(origin, wallFromClick) <= maxRange * maxRange
                    ? wallFromClick
                    : wallFromOrigin;
            }
            else
            {
                wallPos = wallFromOrigin;
            }

            var toCenter = b.Center - wallPos;
            float centerDist = toCenter.Length();
            float inset = Math.Min(85f, centerDist * 0.50f);
            perchPos = centerDist > 1e-3f ? wallPos + (toCenter / centerDist) * inset : wallPos;
            building = b;
            return true;
        }

        static bool IsValidSurfacePointForBuilding(MapBuildingDef b, Vector2 pt, Vector2 origin, float range)
        {
            if (b == null || !Simulation.IsFinite(pt)) return false;
            if (b.AabbDistanceSq(pt) > MaxSurfaceSnapRadius * MaxSurfaceSnapRadius)
                return false;
            float maxOriginDist = range + 280f;
            return Vector2.DistanceSquared(origin, pt) <= maxOriginDist * maxOriginDist;
        }

        static Vector2 NormalizeOrFallback(Vector2 normal, MapBuildingDef b, Vector2 pt, Vector2 origin)
        {
            float lenSq = normal.LengthSquared();
            if (lenSq > 1e-4f && Simulation.IsFinite(normal))
                return normal / MathF.Sqrt(lenSq);
            return ComputeFallbackOutwardNormal(b, pt, origin);
        }

        static Vector2 ComputeFallbackOutwardNormal(MapBuildingDef b, Vector2 wallPt, Vector2 origin)
        {
            if (b != null)
            {
                // Prefer outward vector from building center toward wall point; snap cleanly if near AABB face.
                var fromCenter = wallPt - b.Center;
                float len = fromCenter.Length();
                if (len > 1e-3f)
                    return fromCenter / len;
            }
            var toOrigin = origin - wallPt;
            float oLen = toOrigin.Length();
            return oLen > 1e-3f ? toOrigin / oLen : Vector2.UnitX;
        }

        bool TryResolveGroundLanding(Simulation sim, Vector2 origin, Vector2 aimPoint, out Vector2 landPos)
        {
            landPos = default;
            if (!Simulation.IsFinite(aimPoint)) return false;

            var delta = aimPoint - origin;
            float dist = delta.Length();
            var desired = dist > FinalDiveRange && dist > 1e-4f
                ? origin + (delta / dist) * FinalDiveRange
                : aimPoint;

            if (sim?.Nav != null && sim.Nav.IsLoaded)
            {
                if (sim.Nav.TryFindBuildingAtOrNear(desired, maxDist: 0f, out var hitB)
                    && hitB.TryFindNearestExit(origin, out var exitPt, out _))
                {
                    desired = exitPt;
                }
                landPos = sim.SettleOnNav(desired);
            }
            else
            {
                landPos = desired;
            }

            if (Vector2.DistanceSquared(origin, landPos) < MinSegmentLength * MinSegmentLength)
                return false;
            return true;
        }

        Vector2 ResolveFallbackExitForNode(Simulation sim, NanayaFNode node)
        {
            // When launching W from a wall-cling node without a valid ground aim (e.g. cursor still over a building),
            // dive outward along the wall normal into the street instead of dropping straight down onto the baseboard.
            if (node.IsWall && node.Normal.LengthSquared() > 1e-4f)
            {
                var n = Vector2.Normalize(node.Normal);
                var outward = node.Pos + n * 260f;
                if (sim?.Nav != null && sim.Nav.IsLoaded)
                {
                    if (sim.Nav.TryFindBuildingAtOrNear(outward, maxDist: 0f, out var hitB)
                        && hitB.TryFindNearestExit(node.Pos, out var exitPt, out _))
                    {
                        outward = exitPt;
                    }
                    outward = sim.SettleOnNav(outward);
                }
                if (Vector2.DistanceSquared(node.Pos, outward) >= MinSegmentLength * MinSegmentLength)
                    return outward;
            }
            if (sim?.Nav != null && sim.Nav.IsLoaded && node.BuildingId >= 0
                && sim.Nav.GetBuilding(node.BuildingId) is MapBuildingDef b
                && b.TryFindNearestExit(node.Pos, out var exitPos, out _))
            {
                return sim.SettleOnNav(exitPos);
            }
            return sim != null ? sim.SettleOnNav(FallbackGroundPos) : FallbackGroundPos;
        }

        int GetHitCount(int unitId)
        {
            for (int i = 0; i < hitUnitIds.Count; i++)
                if (hitUnitIds[i] == unitId) return hitUnitCounts[i];
            return 0;
        }

        void IncrementHitCount(int unitId)
        {
            for (int i = 0; i < hitUnitIds.Count; i++)
            {
                if (hitUnitIds[i] == unitId)
                {
                    hitUnitCounts[i]++;
                    return;
                }
            }
            hitUnitIds.Add(unitId);
            hitUnitCounts.Add(1);
        }

        internal override bool HasSnapshotState =>
            Phase != NanayaFPhase.None || nodes.Count > 0 || hitUnitIds.Count > 0 || CasterHeight != 0f
            || LastStrikeDir != default;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(StartPos.X); w.Write(StartPos.Y);
            w.Write(StartHeight);
            w.Write(PerchPos.X); w.Write(PerchPos.Y);
            w.Write(PerchHeight);
            w.Write(PerchBuildingId);
            w.Write(PerchIsWallCling);
            w.Write(PerchNormal.X); w.Write(PerchNormal.Y);
            w.Write(CurrentWallKickNormal.X); w.Write(CurrentWallKickNormal.Y);
            w.Write(StartZone);
            w.Write(FallbackGroundPos.X); w.Write(FallbackGroundPos.Y);
            w.Write(CasterHeight);
            w.Write(CurrentSegment);
            w.Write(BouncesCompleted);
            w.Write(VaultsUsed);
            w.Write(SegmentFromPos.X); w.Write(SegmentFromPos.Y);
            w.Write(SegmentToPos.X); w.Write(SegmentToPos.Y);
            w.Write(SegmentFromHeight);
            w.Write(SegmentToHeight);
            w.Write(SegmentDuration);
            w.Write(SegmentElapsed);
            byte segFlags = (byte)((CurrentSegmentToWall ? 1 : 0)
                | (IsCurrentSegmentFinal ? 2 : 0)
                | (IsCurrentSegmentStrikePlunge ? 4 : 0)
                | (SegmentHitCountered ? 8 : 0));
            w.Write(segFlags);
            w.Write(HomingTargetId);

            bool hasLastStrike = LastStrikeDir.LengthSquared() > 1e-6f;
            w.Write(hasLastStrike);
            if (hasLastStrike)
            {
                w.Write(LastStrikeFromPos.X); w.Write(LastStrikeFromPos.Y);
                w.Write(LastStrikeFromHeight);
                w.Write(LastStrikeToPos.X); w.Write(LastStrikeToPos.Y);
                w.Write(LastStrikeDir.X); w.Write(LastStrikeDir.Y);
                w.Write(LastStrikeCasterHeight);
                w.Write((byte)Math.Clamp(LastStrikeBounceIndex, 0, 255));
                w.Write(LastStrikeIsFinal);
            }

            w.Write((byte)nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                w.Write(n.Pos.X); w.Write(n.Pos.Y);
                w.Write(n.Height);
                w.Write(n.BuildingId);
                w.Write(n.IsWall);
                w.Write(n.IsWallCling);
                w.Write(n.Normal.X); w.Write(n.Normal.Y);
            }

            w.Write((byte)hitUnitIds.Count);
            for (int i = 0; i < hitUnitIds.Count; i++)
            {
                w.Write(hitUnitIds[i]);
                w.Write((byte)Math.Clamp(hitUnitCounts[i], 0, 255));
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte phaseRaw = r.ReadByte();
            float timer = r.ReadSingle();
            var startPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            float startH = r.ReadSingle();
            var perchPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            float perchH = r.ReadSingle();
            int perchBId = r.ReadInt32();
            bool perchCling = r.ReadBoolean();
            var perchNormal = new Vector2(r.ReadSingle(), r.ReadSingle());
            var kickNormal = new Vector2(r.ReadSingle(), r.ReadSingle());
            byte startZone = r.ReadByte();
            var fallbackPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            float casterH = r.ReadSingle();
            int curSeg = r.ReadInt32();
            int bounces = r.ReadInt32();
            int vaultsUsed = r.ReadInt32();
            var segFromPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            var segToPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            float segFromH = r.ReadSingle();
            float segToH = r.ReadSingle();
            float segDur = r.ReadSingle();
            float segElap = r.ReadSingle();
            byte segFlags = r.ReadByte();
            bool segToWall = (segFlags & 1) != 0;
            bool segFinal = (segFlags & 2) != 0;
            bool segStrikePlunge = (segFlags & 4) != 0;
            bool segHitCountered = (segFlags & 8) != 0;
            int homingId = r.ReadInt32();

            if (phaseRaw > (byte)NanayaFPhase.Vaulting
                || (segFlags & ~15) != 0
                || !float.IsFinite(timer) || timer < 0f || timer > 30f
                || !Simulation.IsFinite(startPos) || !Simulation.IsFinite(perchPos) || !Simulation.IsFinite(fallbackPos)
                || !Simulation.IsFinite(perchNormal) || perchNormal.LengthSquared() > 1.15f
                || !Simulation.IsFinite(kickNormal) || kickNormal.LengthSquared() > 1.15f
                || !Simulation.IsFinite(segFromPos) || !Simulation.IsFinite(segToPos)
                || !float.IsFinite(startH) || startH < 0f || startH > 5000f
                || !float.IsFinite(perchH) || perchH < 0f || perchH > 5000f
                || !float.IsFinite(casterH) || casterH < 0f || casterH > 5000f
                || startZone > MapNavGrid.MaxZoneId
                || curSeg < 0 || curSeg > MaxTotalNodes
                || bounces < 0 || bounces > MaxTotalNodes
                || vaultsUsed < 0 || vaultsUsed > 16
                || !float.IsFinite(segFromH) || segFromH < 0f || segFromH > 5000f
                || !float.IsFinite(segToH) || segToH < 0f || segToH > 5000f
                || !float.IsFinite(segDur) || segDur < 0f || segDur > 15f
                || !float.IsFinite(segElap) || segElap < 0f || segElap > 15f
                || homingId < -1)
            {
                throw new InvalidDataException("Bad NanayaF state.");
            }

            bool hasLastStrike = r.ReadBoolean();
            Vector2 lsFromPos = default, lsToPos = default, lsDir = default;
            float lsFromH = 0f, lsCasterH = 0f;
            int lsBounceIdx = 0;
            bool lsIsFinal = false;
            if (hasLastStrike)
            {
                lsFromPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                lsFromH = r.ReadSingle();
                lsToPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                lsDir = new Vector2(r.ReadSingle(), r.ReadSingle());
                lsCasterH = r.ReadSingle();
                lsBounceIdx = r.ReadByte();
                lsIsFinal = r.ReadBoolean();
                if (!Simulation.IsFinite(lsFromPos) || !Simulation.IsFinite(lsToPos) || !Simulation.IsFinite(lsDir)
                    || lsDir.LengthSquared() > 1.15f
                    || !float.IsFinite(lsFromH) || lsFromH < 0f || lsFromH > 5000f
                    || !float.IsFinite(lsCasterH) || lsCasterH < 0f || lsCasterH > 5000f)
                {
                    throw new InvalidDataException("Bad NanayaF last strike state.");
                }
            }

            byte nodeCount = r.ReadByte();
            if (nodeCount > MaxTotalNodes)
                throw new InvalidDataException("Bad NanayaF node count.");

            nodes.Clear();
            for (int i = 0; i < nodeCount; i++)
            {
                var p = new Vector2(r.ReadSingle(), r.ReadSingle());
                float h = r.ReadSingle();
                int bId = r.ReadInt32();
                bool isWall = r.ReadBoolean();
                bool isCling = r.ReadBoolean();
                var nrm = new Vector2(r.ReadSingle(), r.ReadSingle());
                if (!Simulation.IsFinite(p) || !float.IsFinite(h) || h < 0f || h > 5000f || bId < -1
                    || !Simulation.IsFinite(nrm) || nrm.LengthSquared() > 1.15f)
                    throw new InvalidDataException("Bad NanayaF node.");
                nodes.Add(new NanayaFNode
                {
                    Pos = p,
                    Height = h,
                    BuildingId = bId,
                    IsWall = isWall,
                    IsWallCling = isCling,
                    Normal = nrm,
                });
            }

            byte hitCount = r.ReadByte();
            if (hitCount > 64)
                throw new InvalidDataException("Bad NanayaF hit count.");

            hitUnitIds.Clear();
            hitUnitCounts.Clear();
            for (int i = 0; i < hitCount; i++)
            {
                int uid = r.ReadInt32();
                byte cnt = r.ReadByte();
                if (uid < 0 || cnt == 0)
                    throw new InvalidDataException("Bad NanayaF hit entry.");
                hitUnitIds.Add(uid);
                hitUnitCounts.Add(cnt);
            }

            Phase = (NanayaFPhase)phaseRaw;
            Timer = timer;
            StartPos = startPos;
            StartHeight = startH;
            PerchPos = perchPos;
            PerchHeight = perchH;
            PerchBuildingId = perchBId;
            PerchIsWallCling = perchCling;
            PerchNormal = perchNormal;
            CurrentWallKickNormal = kickNormal;
            StartZone = startZone;
            FallbackGroundPos = fallbackPos;
            CasterHeight = casterH;
            CurrentSegment = curSeg;
            BouncesCompleted = bounces;
            VaultsUsed = vaultsUsed;
            SegmentFromPos = segFromPos;
            SegmentToPos = segToPos;
            SegmentFromHeight = segFromH;
            SegmentToHeight = segToH;
            SegmentDuration = segDur;
            SegmentElapsed = segElap;
            CurrentSegmentToWall = segToWall;
            IsCurrentSegmentFinal = segFinal;
            IsCurrentSegmentStrikePlunge = segStrikePlunge;
            SegmentHitCountered = segHitCountered;
            HomingTargetId = homingId;
            LastStrikeFromPos = lsFromPos;
            LastStrikeFromHeight = lsFromH;
            LastStrikeToPos = lsToPos;
            LastStrikeDir = lsDir;
            LastStrikeCasterHeight = lsCasterH;
            LastStrikeBounceIndex = lsBounceIdx;
            LastStrikeIsFinal = lsIsFinal;
        }

        internal override void ResetSnapshotState()
        {
            ResetState();
            ClearLastStrike();
        }
    }

    /// <summary>
    /// Sub-ability replacing Q (add wall bounce / final landing) and W (launch chain) while
    /// <see cref="NanayaF"/> is in <see cref="NanayaFPhase.Planning"/>.
    /// </summary>
    public sealed class NanayaFRouteOrder : Ability, IBuildingTargetAbility
    {
        public NanayaF Owner { get; }
        public bool IsRelease { get; }

        internal NanayaFRouteOrder(NanayaF owner, bool isRelease)
        {
            Owner = owner;
            IsRelease = isRelease;
        }

        public override float RangeHint => Owner != null ? (IsRelease ? Owner.FinalDiveRange : Owner.BounceRange) : 0f;
        public override bool AimOnHudClick => !IsRelease || (Owner != null && !Owner.HasGroundEnd);
        public override bool SuppressesDefaultCastClip(Unit caster) => true;
        internal override bool BreaksInvisibilityOnCast => IsRelease;

        public override (int current, int max) SlotCounter(Unit caster) =>
            !IsRelease && Owner != null ? Owner.SlotCounter(caster) : (0, 0);

        public override bool TryGetRangeOrigin(Simulation sim, Unit caster, out Vector2 origin)
        {
            if (Owner != null && Owner.IsPlanning)
            {
                origin = Owner.LastNodePos;
                return true;
            }
            origin = default;
            return false;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (Owner == null || caster == null || !caster.IsAlive || caster.IsStunned) return false;
            if (!TohnoShikiD.IsPureNanaya(caster) || Owner.Phase != NanayaFPhase.Planning) return false;
            if (IsRelease) return true;
            return !Owner.HasGroundEnd;
        }

        // IBuildingTargetAbility: Q highlights valid next buildings (always exterior wall-kick) and also accepts ground clicks as final dive.
        public float BuildingCastRange(Unit caster) => Owner != null ? (IsRelease ? Owner.FinalDiveRange : Owner.BounceRange) : 0f;
        public bool BuildingAllowsGroundFallback(Unit caster) => true;
        public bool BuildingPrefersWallKick(Unit caster) => !IsRelease;
        public Vector2 BuildingRangeOrigin(Unit caster) => Owner != null && Owner.IsPlanning ? Owner.LastNodePos : (caster?.Position ?? default);
        public bool ShouldHighlightBuildings(Simulation sim, Unit caster) =>
            !IsRelease && Owner != null && TohnoShikiD.IsPureNanaya(caster)
            && Owner.IsPlanning && !Owner.HasGroundEnd && Owner.WallBouncesPlanned < Owner.MaxWallBounces;

        public bool IsBuildingTargetValid(Simulation sim, Unit caster, int buildingId, out string rejectReason)
        {
            if (IsRelease || Owner == null)
            {
                rejectReason = null;
                return false;
            }
            return Owner.IsNextBounceBuildingValid(sim, caster, buildingId, out rejectReason);
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = IsRelease
                ? Owner.LaunchFromOrder(sim, caster, target)
                : Owner.AddRouteNode(sim, caster, target);
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (IsRelease) Owner.LaunchFromOrder(sim, caster, target);
            else Owner.AddRouteNode(sim, caster, target);
        }
    }
}
