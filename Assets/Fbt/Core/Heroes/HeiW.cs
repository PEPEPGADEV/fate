using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum HeiGrappleState : byte
    {
        Idle = 0,
        Shooting = 1,
        Pulling = 2,
        Gliding = 3,
        Sliding = 4,
        Diving = 5,
        AirCarry = 6,
        AirSlash = 7,
        AirSlamDive = 8,
        GroundSpin = 9,
        StunFall = 10,
    }

    /// <summary>
    /// Hei W: Direct 3D Newtonian grapple-wire pull with real velocity/acceleration inertia,
    /// seamless momentum-preserving mid-air re-grappling, ballistic detach flight,
    /// interior building pass-through, and grounded landing slide inertia.
    /// </summary>
    public sealed partial class HeiW : Ability, IChargeAbility, IGrappleAnchorAbility
    {
        public const string Name = "hei_w";

        public const int CueShoot = 1;
        public const int CueLatch = 2;
        public const int CueRelease = 3;
        public const int CueLand = 4;
        public const int CueBite = 5;
        public const int CueFastDrop = 8;
        public const int CueSlamLand = 9;

        public const float GroundBiteDuration = 0.055f;
        public const float DoubleStopWindow = 0.42f;

        const float MaxAnchorHeightAboveGround = 1500f;
        const float MinAnchorHeightAboveGround = 45f;
        const float LowAnchorHeightThreshold = 210f;
        const float MinChainTime = 0.09f;
        const float ObstacleSearchRadius = 160f;
        const float MaxGlideDuration = 2.4f;
        const float MaxDiveDuration = 0.90f;
        const float MaxSlideDuration = 0.65f;
        const float GroundClearanceMin = 28f;
        const float MaxLaunchSpeed = 2150f;
        const float MaxReleaseVelZ = 760f;
        const float FastDropInitialVelZ = -2150f;
        const float FastDropGravity = 4800f;
        const float FastDropMaxVelZ = -3400f;
        const float FastDropMaxHorizSpeed = 280f;
        const float GlideTurnRateRad = 5.4f; // ~310 deg/s aerodynamic air-steering toward RMB move clicks
        const int PhysicsSubSteps = 2;

        public int MaxCharges { get; set; } = 1;
        public float ChargeRestoreTime { get; set; } = 15.0f;
        public float MaxRange { get; set; } = 1700f;
        public float MinRange { get; set; } = 140f;
        public float ShootDuration { get; set; } = 0.095f;
        public float ChainShootDuration { get; set; } = 0.045f;
        public float StartPullSpeed { get; set; } = 540f;
        public float PullAccel { get; set; } = 7200f;
        public float MaxPullSpeed { get; set; } = 2050f;
        public float MaxPullDuration { get; set; } = 1.15f;
        public float ReleaseRadius { get; set; } = 175f;
        public float PullGravity { get; set; } = 980f;
        public float GlideGravity { get; set; } = 1380f;
        public float ReleaseUpBoost { get; set; } = 260f;
        public float SlideDrag { get; set; } = 4.2f;
        public int SlamCombatLevel { get; set; } = 1;
        public float SlamRadius { get; set; } = 260f;
        public float SlamStunDuration { get; set; } = 0.65f;
        public float SlamDamageAgiMult { get; set; } = 2.75f;

        struct AirComboTargetCooldown
        {
            public int UnitId;
            public float Remaining;
        }

        readonly List<AirComboTargetCooldown> airComboTargetCooldowns = new List<AirComboTargetCooldown>(4);

        public int Charges { get; private set; } = 1;
        public float ChargeRestoreRemaining { get; private set; }
        int lastMaxCharges = 1;
        float lastChargeRestoreTotal = 15.0f;

        public HeiW()
        {
            Charges = MaxCharges;
            lastMaxCharges = MaxCharges;
            lastChargeRestoreTotal = ChargeRestoreTime;
        }
        public HeiGrappleState State { get; private set; }
        public Vector2 AnchorXY { get; private set; }
        public float AnchorZ { get; private set; }
        public Vector2 VelXY { get; private set; }
        public float VelZ { get; private set; }
        public float CurZ { get; private set; }
        public float WireTension { get; private set; }
        public float PhaseTime { get; private set; }
        public float ActiveShootDuration { get; private set; }
        public byte StartZone { get; private set; }
        public ushort StartComponent { get; private set; }

        bool fromAirChainShoot;
        public bool IsFromAirChain => fromAirChainShoot;
        bool isGroundPull;
        public bool IsGroundPulling => State == HeiGrappleState.Pulling && isGroundPull;
        public bool IsGroundSpinning => State == HeiGrappleState.GroundSpin;
        bool hasBitten;
        public float ActiveWireTravelDuration =>
            fromAirChainShoot ? ActiveShootDuration : MathF.Max(0.02f, ActiveShootDuration - GroundBiteDuration);
        public bool IsWireBiting =>
            State == HeiGrappleState.Shooting && !fromAirChainShoot && PhaseTime >= ActiveWireTravelDuration;
        public float WireBiteProgress =>
            !IsWireBiting ? 0f : Math.Clamp((PhaseTime - ActiveWireTravelDuration) / GroundBiteDuration, 0f, 1f);
        bool hasApproachedAnchor;
        sbyte reverseWhipSign;
        bool hasGlideSteer;
        Vector2 glideSteerPoint;
        public bool HasGlideSteer => hasGlideSteer;
        public Vector2 GlideSteerPoint => glideSteerPoint;
        bool hasPostLandMove;
        Vector2 postLandMovePoint;
        Vector2 preCastVelXY;
        float stopTapRemaining;

        public bool IsAirborne =>
            State == HeiGrappleState.Shooting
            || State == HeiGrappleState.Pulling
            || State == HeiGrappleState.Gliding
            || State == HeiGrappleState.Diving
            || State == HeiGrappleState.StunFall
            || IsAirComboActive;

        public bool IsDiving => State == HeiGrappleState.Diving;

        public bool IsWireAttached =>
            State == HeiGrappleState.Shooting
            || State == HeiGrappleState.Pulling;

        public bool IsSliding => State == HeiGrappleState.Sliding;

        public int EffectiveMaxCharges(Unit caster) =>
            MaxCharges
            + (HeiTalents.HasExtraWireCharge(caster) ? HeiTalents.ExtraWireBonusWCharges : 0)
            + (HeiTalents.HasSkyReaper(caster) ? HeiTalents.SkyReaperBonusWCharges : 0)
            + (HeiCombo.Of(caster)?.IsActiveFor(caster) == true ? HeiCombo.BlackoutBonusWCharges : 0);

        public float EffectiveChargeRestoreTime(Unit caster)
        {
            float baseTime = ChargeRestoreTime;
            if (HeiCombo.Of(caster)?.IsActiveFor(caster) == true)
                baseTime *= HeiCombo.BlackoutWCooldownMultiplier;
            return baseTime * (caster != null ? caster.CooldownMultiplier : 1f);
        }

        public override bool AimOnHudClick => true;
        public override float RangeHint => MaxRange;
        public override int BaseCombatLevel => 0;
        // The wire itself has no LVL; the slam, the yank and the throw have, and only while they strike.
        int strikeLevel;
        internal override int HitLevel(Unit caster) => strikeLevel;
        public override DamageKind DamageKind => DamageKind.None;
        public override bool CanBypassCooldown(Unit caster) =>
            State == HeiGrappleState.Pulling
            || State == HeiGrappleState.Shooting;
        public override (int current, int max) SlotCounter(Unit caster) =>
            (Charges, EffectiveMaxCharges(caster));
        public override (float remaining, float total) ChargeCooldown =>
            ChargeRestoreRemaining > 0f
                ? (ChargeRestoreRemaining, lastChargeRestoreTotal > 1e-4f ? lastChargeRestoreTotal : ChargeRestoreTime)
                : (0f, 0f);

        internal override bool AffectsUnitHeight => true;
        internal override bool CanElevateOtherUnits => true;
        internal override bool PreservesMoveOnCast => true;
        internal override bool BreaksInvisibilityOnCast => false;
        internal override bool BlocksOrder(Unit caster, Order order) => IsAirComboActive;
        internal override bool BlocksActions(Unit caster) => IsAirborne || State == HeiGrappleState.GroundSpin;
        internal override bool GrantsFreePathingActive(Unit caster) => IsAirborne && !isGroundPull;
        internal override bool HasSnapshotState =>
            State != HeiGrappleState.Idle
            || Charges != MaxCharges
            || ChargeRestoreRemaining > 0f
            || AnchorUnitId >= 0
            || AirComboTargetId >= 0
            || AirComboUsedThisFlight
            || IsTowing
            || TowSpinActive
            || ThrownUnitId >= 0
            || DaggerDiveCount > 0
            || AirTDropActive
            || airComboTargetCooldowns.Count > 0;

        public float GrappleMaxRange(Unit caster) => MaxRange;

        public bool HasUnlimitedCharges(Simulation sim, Unit caster) =>
            sim != null && sim.Wtf;

        public bool IsGrappleActive(Unit caster) => IsAirborne;

        public bool TryGetGrappleAnchor(Unit caster, out Vector2 anchorXY, out float anchorZ)
        {
            if (IsWireAttached)
            {
                anchorXY = AnchorXY;
                anchorZ = AnchorZ;
                return true;
            }
            anchorXY = default;
            anchorZ = 0f;
            return false;
        }

        public static HeiW FromData()
        {
            var data = HeroData.Ability(Name);
            var v = Kv1.Block(data, "AbilityValues");
            int maxCh = Math.Max(1, (int)Kv1.Float(v, "max_charges", 1f));
            return new HeiW
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 0.2f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 0.25f),
                MaxCharges = maxCh,
                Charges = maxCh,
                lastMaxCharges = maxCh,
                ChargeRestoreTime = Kv1.Float(v, "charge_restore_time", 15.0f),
                lastChargeRestoreTotal = Kv1.Float(v, "charge_restore_time", 15.0f),
                MaxRange = Kv1.Float(v, "max_range", 1700f),
                MinRange = Kv1.Float(v, "min_range", 140f),
                ShootDuration = Kv1.Float(v, "shoot_duration", 0.095f),
                ChainShootDuration = Kv1.Float(v, "chain_shoot_duration", 0.045f),
                StartPullSpeed = Kv1.Float(v, "start_pull_speed", 540f),
                PullAccel = Kv1.Float(v, "pull_accel", 7200f),
                MaxPullSpeed = Kv1.Float(v, "max_pull_speed", 2050f),
                MaxPullDuration = Kv1.Float(v, "max_pull_duration", 1.15f),
                ReleaseRadius = Kv1.Float(v, "release_radius", 175f),
                PullGravity = Kv1.Float(v, "pull_gravity", 980f),
                GlideGravity = Kv1.Float(v, "glide_gravity", 1380f),
                ReleaseUpBoost = Kv1.Float(v, "release_up_boost", 260f),
                SlideDrag = Kv1.Float(v, "slide_drag", 4.2f),
                SlamCombatLevel = Math.Max(1, (int)Kv1.Float(v, "slam_combat_level", 1f)),
                SlamRadius = Math.Max(60f, Kv1.Float(v, "slam_radius", 260f)),
                SlamStunDuration = Math.Max(0f, Kv1.Float(v, "slam_stun_duration", 0.65f)),
                SlamDamageAgiMult = Math.Max(0f, Kv1.Float(v, "slam_damage_agi_mult", 2.75f)),
            };
        }

        public static HeiW Of(Unit unit) => unit?.FindAbility<HeiW>();

        public float RawSlamDamage(Unit caster) => (caster?.Agility ?? 0f) * SlamDamageAgiMult;

        public float RefillCharges(Unit caster)
        {
            int cap = EffectiveMaxCharges(caster);
            lastMaxCharges = cap;
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            int missing = Math.Max(0, cap - Charges);
            float restored = missing > 0
                ? (ChargeRestoreRemaining > 1e-4f ? ChargeRestoreRemaining : total) + Math.Max(0, missing - 1) * total
                : 0f;
            Charges = cap;
            ChargeRestoreRemaining = 0f;
            return restored;
        }

        internal void RestoreOneCharge(Unit caster = null)
        {
            int cap = caster != null ? EffectiveMaxCharges(caster) : Math.Max(MaxCharges, lastMaxCharges);
            if (Charges >= cap) return;
            Charges++;
            if (Charges >= cap) ChargeRestoreRemaining = 0f;
        }

        internal void OnTalentsChanged(Unit caster, int unlockedNode)
        {
            int cap = EffectiveMaxCharges(caster);
            lastMaxCharges = cap;
            if (unlockedNode == HeiTalents.ExtraWireCharge)
                Charges = Math.Min(cap, Charges + HeiTalents.ExtraWireBonusWCharges);
            else if (unlockedNode == HeiTalents.SkyReaper)
                Charges = Math.Min(cap, Charges + HeiTalents.SkyReaperBonusWCharges);
            else if (Charges > cap)
                Charges = cap;
            if (Charges >= cap)
                ChargeRestoreRemaining = 0f;
            else if (ChargeRestoreRemaining <= 0f && caster != null)
            {
                float total = EffectiveChargeRestoreTime(caster);
                lastChargeRestoreTotal = total;
                ChargeRestoreRemaining = total;
            }
        }

        public bool IsAirComboTargetOnCooldown(int unitId)
        {
            if (unitId < 0) return false;
            for (int i = 0; i < airComboTargetCooldowns.Count; i++)
                if (airComboTargetCooldowns[i].UnitId == unitId && airComboTargetCooldowns[i].Remaining > 1e-4f)
                    return true;
            return false;
        }

        void SetAirComboTargetCooldown(int unitId, float duration)
        {
            if (unitId < 0 || duration <= 0f) return;
            for (int i = 0; i < airComboTargetCooldowns.Count; i++)
            {
                if (airComboTargetCooldowns[i].UnitId == unitId)
                {
                    var entry = airComboTargetCooldowns[i];
                    if (duration > entry.Remaining)
                    {
                        entry.Remaining = duration;
                        airComboTargetCooldowns[i] = entry;
                    }
                    return;
                }
            }
            if (airComboTargetCooldowns.Count < 64)
                airComboTargetCooldowns.Add(new AirComboTargetCooldown { UnitId = unitId, Remaining = duration });
        }

        void TickAirComboTargetCooldowns(float dt)
        {
            if (airComboTargetCooldowns.Count == 0 || dt <= 0f) return;
            for (int i = airComboTargetCooldowns.Count - 1; i >= 0; i--)
            {
                var entry = airComboTargetCooldowns[i];
                entry.Remaining -= dt;
                if (entry.Remaining <= 1e-4f)
                    airComboTargetCooldowns.RemoveAt(i);
                else
                    airComboTargetCooldowns[i] = entry;
            }
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster) || IsAirComboActive || DaggerDiveActive
                || State == HeiGrappleState.GroundSpin)
                return false;
            if (State == HeiGrappleState.Pulling || State == HeiGrappleState.Shooting)
                return true;
            if (State == HeiGrappleState.Gliding || State == HeiGrappleState.Diving)
                return IsReady && HasChargeOrFreeAirDagger(sim, caster);
            return base.CanUseInCurrentState(sim, caster) && HasChargeOrFreeAirDagger(sim, caster);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            HasChargeOrFreeAirDagger(sim, caster);

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (State == HeiGrappleState.Pulling || State == HeiGrappleState.Shooting)
                return true;
            return TryResolveAnchor(sim, caster, target, out _, out _, out _);
        }

        protected internal override void PrepareCast(Simulation sim, Unit caster, CastTarget target)
        {
            // Capture pre-cast ground velocity (running stride or slide inertia) before planting for the 0.2s throw.
            if (State == HeiGrappleState.Sliding && VelXY.LengthSquared() > 100f)
                preCastVelXY = VelXY;
            else if (caster.MoveTarget is Vector2 goal && Simulation.TryDirection(caster.Position, goal, out var mDir, out _))
                preCastVelXY = mDir * caster.CurrentMoveSpeed;
            else
                preCastVelXY = Vector2.Zero;

            caster.MoveTarget = null;
            var aimPoint = target.Unit != null && target.Unit.IsAlive ? target.Unit.Position : target.Point;
            if (Simulation.TryDirection(caster.Position, aimPoint, out var toAnchor, out _))
                Simulation.Face(caster, toAnchor, instant: true);
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (State == HeiGrappleState.Idle || State == HeiGrappleState.GroundSpin || State == HeiGrappleState.StunFall || IsAirComboActive
                || caster == null || !caster.IsAlive) return false;

            if (State == HeiGrappleState.Sliding)
            {
                if (order.Kind == OrderKind.Stop)
                {
                    State = HeiGrappleState.Idle;
                    VelXY = Vector2.Zero;
                    PhaseTime = 0f;
                }
                return false;
            }

            if (Simulation.IsEffectivelyStunned(caster)) return false;

            if (DaggerDiveActive)
                return order.Kind == OrderKind.Move || order.Kind == OrderKind.AttackMove || order.Kind == OrderKind.Stop;

            if (order.Kind == OrderKind.Stop)
            {
                if (State == HeiGrappleState.Shooting || State == HeiGrappleState.Pulling)
                {
                    hasPostLandMove = false;
                    ReleaseWire(sim, caster, dismountTarget: null, boost: false);
                    stopTapRemaining = DoubleStopWindow;
                    return true;
                }
                if (State == HeiGrappleState.Gliding)
                {
                    if (stopTapRemaining > 0f)
                        StartFastDrop(sim, caster);
                    else
                        stopTapRemaining = DoubleStopWindow;
                    return true;
                }
                if (State == HeiGrappleState.Diving)
                    return true;
                return false;
            }

            if (order.Kind == OrderKind.AttackMove && order.TargetUnitId >= 0 && !TowSpinActive
                && HeiE.Of(caster) is HeiE heiE && sim.GetUnit(order.TargetUnitId) is Unit atkTarget
                && heiE.TryTriggerBackstab(sim, caster, atkTarget))
                return true;

            if (order.Kind == OrderKind.AttackMove && order.TargetUnitId < 0 && !isGroundPull && !TowSpinActive)
            {
                HeiDaggerNetwork.Of(caster)?.LaunchSingleAirDagger(sim, caster, order.Point);
                return true;
            }

            if (order.Kind != OrderKind.Move && order.Kind != OrderKind.AttackMove)
                return false;

            switch (State)
            {
                case HeiGrappleState.Shooting:
                    hasPostLandMove = true;
                    postLandMovePoint = order.Point;
                    return true;

                case HeiGrappleState.Pulling:
                    if (PhaseTime < 0.08f)
                        return true;
                    hasGlideSteer = true;
                    glideSteerPoint = order.Point;
                    hasPostLandMove = true;
                    postLandMovePoint = order.Point;
                    ReleaseWire(sim, caster, dismountTarget: order.Point, boost: true);
                    return true;

                case HeiGrappleState.Gliding:
                    hasGlideSteer = true;
                    glideSteerPoint = order.Point;
                    hasPostLandMove = true;
                    postLandMovePoint = order.Point;
                    return true;

                case HeiGrappleState.Diving:
                    hasPostLandMove = true;
                    postLandMovePoint = order.Point;
                    return true;

                default:
                    return false;
            }
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (State == HeiGrappleState.Idle || State == HeiGrappleState.Sliding || State == HeiGrappleState.GroundSpin) return false;
            if (IsAirComboActive || DaggerDiveActive || State == HeiGrappleState.StunFall)
            {
                handled = false;
                return true;
            }
            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster)) return false;

            if (State == HeiGrappleState.Shooting)
            {
                handled = true;
                return true;
            }

            bool hasPaidCharge = Charges > 0 || HasUnlimitedCharges(sim, caster);
            if (State == HeiGrappleState.Gliding || State == HeiGrappleState.Diving)
            {
                if (!IsReady || !HasChargeOrFreeAirDagger(sim, caster)
                    || !TryResolveAnchor(sim, caster, target, out var newXY, out float newZ, out int newUnitId, out bool isAirDagger)
                    || (!isAirDagger && !hasPaidCharge))
                {
                    handled = false;
                    return true;
                }
                CompleteWireChargeSpend(sim, caster, isAirDagger);
                StartWireShoot(sim, caster, newXY, newZ, fromAirChain: true, anchorUnitId: newUnitId);
                handled = true;
                return true;
            }

            // While Pulling:
            // - Clicking a NEW 3D obstacle/rooftop/ally chains immediately in mid-air (0.0s castpoint, 100% velocity preserved!).
            // - Pressing W in open air releases the wire cleanly into ballistic flight.
            bool explicitNewAnchor = target.IsVector || IsDirectObstacleTarget(sim, target.Point)
                || (HeiTalents.HasSkyReaper(caster) && target.Unit != null && IsValidUnitAnchor(sim, caster, target.Unit, 0.40f, 85f));
            if (State == HeiGrappleState.Pulling && PhaseTime >= MinChainTime
                && HasChargeOrFreeAirDagger(sim, caster) && explicitNewAnchor
                && TryResolveAnchor(sim, caster, target, out var chainXY, out float chainZ, out int chainUnitId, out bool chainAirDagger)
                && (chainAirDagger || hasPaidCharge)
                && ((chainUnitId >= 0 && chainUnitId != AnchorUnitId) || Vector2.DistanceSquared(chainXY, AnchorXY) > 110f * 110f))
            {
                CompleteWireChargeSpend(sim, caster, chainAirDagger);
                StartWireShoot(sim, caster, chainXY, chainZ, fromAirChain: true, anchorUnitId: chainUnitId);
                handled = true;
                return true;
            }

            if (State == HeiGrappleState.Pulling)
            {
                ReleaseWire(sim, caster, dismountTarget: target.Point, boost: true);
                handled = true;
                return true;
            }

            handled = true;
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (!TryResolveAnchor(sim, caster, target, out var anchorXY, out float anchorZ, out int anchorUnitId, out bool isAirDagger))
                return;
            CompleteWireChargeSpend(sim, caster, isAirDagger);
            StartWireShoot(sim, caster, anchorXY, anchorZ, fromAirChain: false, anchorUnitId: anchorUnitId);
        }

        void StartWireShoot(Simulation sim, Unit caster, Vector2 anchorXY, float anchorZ, bool fromAirChain, int anchorUnitId = -1)
        {
            float groundZ = GroundAt(sim, caster.Position);
            if (!fromAirChain)
            {
                CurZ = MathF.Max(groundZ, groundZ + sim.UnitHeight(caster));
                if (sim.Nav != null && sim.Nav.IsLoaded)
                {
                    sim.Nav.ResolveZoneAndComponent(caster.Position, out byte z, out ushort comp);
                    StartZone = z;
                    StartComponent = comp;
                }
                else
                {
                    StartZone = MapNavGrid.ZoneArena;
                    StartComponent = 0;
                }

                if (State != HeiGrappleState.Sliding)
                    VelXY = Vector2.Zero;
                VelZ = 0f;
                fromAirChainShoot = false;
                isGroundPull = (anchorZ - GroundAt(sim, anchorXY) < LowAnchorHeightThreshold) && (CurZ - groundZ <= 24f);
                AirComboUsedThisFlight = false;
            }
            else
            {
                preCastVelXY = Vector2.Zero;
                // Mid-air re-grapple: preserve 100% of live 3D velocity (VelXY, VelZ) with zero snap.
                fromAirChainShoot = true;
                isGroundPull = false;
            }

            hasApproachedAnchor = false;
            hasBitten = false;
            reverseWhipSign = 0;
            hasGlideSteer = false;
            glideSteerPoint = default;
            hasPostLandMove = false;
            postLandMovePoint = default;
            stopTapRemaining = 0f;

            caster.MoveTarget = null;
            caster.ClearBufferedOrders();
            AnchorXY = anchorXY;
            AnchorZ = anchorZ;
            AnchorUnitId = anchorUnitId;
            State = HeiGrappleState.Shooting;
            PhaseTime = 0f;
            WireTension = 0.14f;

            float dXY = Vector2.Distance(caster.Position, anchorXY);
            float dZ = anchorZ - CurZ;
            float dist3D = MathF.Sqrt(dXY * dXY + dZ * dZ);
            ActiveShootDuration = fromAirChain
                ? Math.Clamp(dist3D / 22000f, ChainShootDuration, 0.072f)
                : Math.Clamp(dist3D / 9500f, ShootDuration, 0.145f) + GroundBiteDuration;

            // Always turn toward the anchor when firing the wire (View turns smoothly at 1440 deg/s — zero 1-frame snap,
            // and the wire always shoots cleanly from Hei's throwing hand instead of out of his back!).
            var toAnchor = anchorXY - caster.Position;
            if (toAnchor.LengthSquared() > 1e-4f)
                Simulation.Face(caster, Vector2.Normalize(toAnchor), instant: true);

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: anchorXY, secondaryId: CueShoot);
        }

        bool IsLowAnchor(Simulation sim) =>
            AnchorZ - GroundAt(sim, AnchorXY) < LowAnchorHeightThreshold;

        void OnWireLatched(Simulation sim, Unit caster)
        {
            State = HeiGrappleState.Pulling;
            PhaseTime = 0f;

            float gZ = GroundAt(sim, caster.Position);
            Vector2 toXY = AnchorXY - caster.Position;
            float distXY = toXY.Length();
            bool lowAnchor = IsLowAnchor(sim);
            float aimZ = lowAnchor ? MathF.Max(AnchorZ, gZ + 45f) : MathF.Max(AnchorZ, gZ + 200f);
            float toZ = aimZ - CurZ;
            float dist3D = MathF.Sqrt(distXY * distXY + toZ * toZ);
            float dirZ = dist3D > 1e-3f ? toZ / dist3D : 0.25f;

            if (!fromAirChainShoot)
            {
                Vector2 carryVel = VelXY.LengthSquared() > 25f ? VelXY * 0.45f : preCastVelXY * 0.35f;
                Vector2 flatDir = distXY > 1e-3f ? toXY / distXY : Simulation.SafeForward(caster);
                VelXY = carryVel + flatDir * StartPullSpeed;
                if (isGroundPull || lowAnchor)
                {
                    // Low anchor (hydrant, cone, car, grounded unit): pull fast along the ground with ZERO takeoff!
                    isGroundPull = true;
                    CurZ = gZ;
                    VelZ = 0f;
                }
                else
                {
                    // High anchor (rooftop, wall, streetlamp, tree): athletic spring-off into 3D flight.
                    float takeoffZ = Math.Clamp(230f + dirZ * 320f, 210f, 440f);
                    VelZ = MathF.Max(VelZ, takeoffZ);
                }
                WireTension = 0.98f;
            }
            else
            {
                // Mid-air re-grapple: keep live 3D velocity continuous; pick consistent side for tight U-whip if reversing 180 deg.
                WireTension = 0.92f;
                if (distXY > 1e-3f)
                {
                    Vector2 flatTo = toXY / distXY;
                    float cross = flatTo.X * VelXY.Y - flatTo.Y * VelXY.X;
                    reverseWhipSign = cross >= 0f ? (sbyte)1 : (sbyte)-1;
                    hasApproachedAnchor = Vector2.Dot(VelXY, flatTo) > 180f;
                }
            }

            if (distXY > 1e-3f)
            {
                Vector2 flatTo = toXY / distXY;
                if (Vector2.Dot(VelXY, flatTo) < 220f)
                    Simulation.Face(caster, flatTo, instant: true);
                else if (VelXY.LengthSquared() > 25f)
                    Simulation.Face(caster, Vector2.Normalize(VelXY), instant: true);
            }
            else if (VelXY.LengthSquared() > 25f)
            {
                Simulation.Face(caster, Vector2.Normalize(VelXY), instant: true);
            }

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: AnchorXY, secondaryId: CueLatch);
            TryStartTow(sim, caster);
        }

        void ReleaseWire(Simulation sim, Unit caster, Vector2? dismountTarget, bool boost)
        {
            if (State != HeiGrappleState.Pulling && State != HeiGrappleState.Shooting)
                return;

            float groundZ = GroundAt(sim, caster.Position);
            float aboveGround = MathF.Max(0f, CurZ - groundZ);
            bool lowAnchor = IsLowAnchor(sim);
            bool stayGrounded = isGroundPull || (lowAnchor && aboveGround <= 18f);

            Vector2 curDir = VelXY.LengthSquared() > 25f
                ? Vector2.Normalize(VelXY)
                : Simulation.SafeForward(caster);
            float speed = VelXY.Length();

            if (stayGrounded)
            {
                Vector2 slideDir = curDir;
                if (boost && dismountTarget is Vector2 aimPt
                    && Simulation.TryDirection(caster.Position, aimPt, out var aimDir, out double aimDist)
                    && aimDist > 40.0)
                {
                    var blended = curDir * 0.78f + aimDir * 0.22f;
                    slideDir = blended.LengthSquared() > 1e-4f ? Vector2.Normalize(blended) : aimDir;
                }
                float slideSpeed = boost ? Math.Clamp(speed, 760f, MaxLaunchSpeed) : MathF.Min(speed * 0.72f, 760f);
                VelXY = slideDir * slideSpeed;
                VelZ = 0f;
                CurZ = groundZ;
                isGroundPull = false;
                AnchorUnitId = -1;
                Simulation.Face(caster, slideDir, instant: true);

                int relIdx = caster.abilities.IndexOf(this);
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, relIdx, position: caster.Position, secondaryId: CueRelease);
                LandWithInertia(sim, caster);
                return;
            }

            State = HeiGrappleState.Gliding;
            AnchorUnitId = -1;
            isGroundPull = false;
            PhaseTime = 0f;
            WireTension = 0f;

            if (boost)
            {
                Vector2 launchDir = curDir;
                if (dismountTarget is Vector2 aimPt
                    && Simulation.TryDirection(caster.Position, aimPt, out var aimDir, out double aimDist)
                    && aimDist > 40.0)
                {
                    // Keep real built-up momentum while allowing subtle manual dismount steering toward cursor.
                    var blended = curDir * 0.78f + aimDir * 0.22f;
                    launchDir = blended.LengthSquared() > 1e-4f ? Vector2.Normalize(blended) : aimDir;
                }

                float launchSpeed = Math.Clamp(speed, 760f, MaxLaunchSpeed);
                VelXY = launchDir * launchSpeed;
                if (lowAnchor)
                {
                    // Chained from mid-air down to a low object: never vault back into the sky!
                    VelZ = Math.Clamp(MathF.Min(VelZ, 20f), -520f, 20f);
                }
                else
                {
                    // Slingshot carry-through: preserve upward speed + athletic vault lift on auto-detach so Hei soars over rooftops!
                    bool autoSlingshot = !dismountTarget.HasValue;
                    float minVaultZ = autoSlingshot
                        ? (aboveGround > 320f ? 210f : ReleaseUpBoost + 50f)
                        : (aboveGround > 260f ? 90f : ReleaseUpBoost);
                    float liftedZ = autoSlingshot ? MathF.Max(VelZ + 110f, minVaultZ) : MathF.Max(VelZ, minVaultZ);
                    VelZ = Math.Clamp(liftedZ, -260f, MaxReleaseVelZ);
                }
                Simulation.Face(caster, launchDir, instant: true);
            }
            else
            {
                VelXY = curDir * MathF.Min(speed * 0.72f, 760f);
                VelZ = MathF.Min(VelZ, lowAnchor ? 0f : 80f);
            }

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueRelease);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt) =>
            TickAirComboTargetCooldowns(dt);

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            TickAirComboTargetCooldowns(dt);
            int cap = EffectiveMaxCharges(caster);
            lastMaxCharges = cap;
            float restoreTotal = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = restoreTotal;
            if (Charges > cap)
            {
                Charges = cap;
                ChargeRestoreRemaining = 0f;
            }
            else if (Charges < cap)
            {
                if (HasUnlimitedCharges(sim, caster))
                {
                    Charges = cap;
                    ChargeRestoreRemaining = 0f;
                }
                else
                {
                    if (ChargeRestoreRemaining <= 0f)
                        ChargeRestoreRemaining = restoreTotal;
                    ChargeRestoreRemaining -= cdDt;
                    if (ChargeRestoreRemaining <= 1e-4f)
                    {
                        Charges++;
                        ChargeRestoreRemaining = Charges < cap
                            ? restoreTotal
                            : 0f;
                    }
                }
            }
            else if (ChargeRestoreRemaining > 0f)
            {
                ChargeRestoreRemaining = 0f;
            }
            if (ThrownUnitId >= 0)
                StepThrownUnit(sim, caster, dt);
            if (State == HeiGrappleState.StunFall)
            {
                float fallDt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Dash);
                PhaseTime += fallDt;
                StepStunFall(sim, caster, fallDt);
            }
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (State == HeiGrappleState.Idle) return false;
            float stepDt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Dash);
            PhaseTime += stepDt;
            if (stopTapRemaining > 0f)
                stopTapRemaining = MathF.Max(0f, stopTapRemaining - stepDt);
            if (StepDaggerDiveWait(sim, caster, stepDt)) return true;

            switch (State)
            {
                case HeiGrappleState.Shooting:
                    StepShooting(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.Pulling:
                    StepPulling(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.Gliding:
                    StepGliding(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.Diving:
                    StepDiving(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.AirCarry:
                    StepAirCarry(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.AirSlash:
                    StepAirSlash(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.AirSlamDive:
                    StepAirSlamDive(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.GroundSpin:
                    StepGroundSpin(sim, caster, stepDt);
                    return true;
                case HeiGrappleState.StunFall:
                    return true;
                case HeiGrappleState.Sliding:
                    StepSliding(sim, caster, stepDt);
                    return false; // Grounded inertia: never blocks casting, walking, or attacks.
                default:
                    return false;
            }
        }

        void StepShooting(Simulation sim, Unit caster, float dt)
        {
            if (!RefreshUnitAnchor(sim, caster))
            {
                ReleaseWire(sim, caster, dismountTarget: null, boost: false);
                return;
            }
            if (fromAirChainShoot)
            {
                // Seamless mid-air physics: preserve full ballistic flight while the new wire shoots out,
                // while facing the new anchor so Hei visibly throws the wire forward from his hand!
                VelZ -= GlideGravity * 0.75f * dt;
                var nextPos = ClampInsideZone(sim, caster.Position, caster.Position + VelXY * dt);
                caster.Position = nextPos;
                float gZ = GroundAt(sim, nextPos);
                CurZ = MathF.Max(gZ + GroundClearanceMin, CurZ + VelZ * dt);
                var toAnchor = AnchorXY - nextPos;
                if (toAnchor.LengthSquared() > 1e-4f)
                    Simulation.Face(caster, Vector2.Normalize(toAnchor), instant: true);
                if (IsTowing)
                    StepTow(sim, caster, dt);
                else
                    TryStartTow(sim, caster);
            }
            else if (VelXY.LengthSquared() > 1f)
            {
                VelXY *= MathF.Exp(-4.0f * dt);
                caster.Position = SlideGroundPosition(sim, caster.Position, VelXY * dt);
                CurZ = GroundAt(sim, caster.Position);
            }
            if (!fromAirChainShoot && IsTowing)
                StepTow(sim, caster, dt);
            if (!fromAirChainShoot && AnchorUnitId >= 0)
            {
                var toAlly = AnchorXY - caster.Position;
                if (toAlly.LengthSquared() > 1e-4f)
                    Simulation.Face(caster, Vector2.Normalize(toAlly), instant: true);
            }

            float shootDur = ActiveShootDuration > 0.01f ? ActiveShootDuration : ShootDuration;
            if (!fromAirChainShoot)
            {
                float travelDur = ActiveWireTravelDuration;
                if (PhaseTime >= travelDur)
                {
                    if (!hasBitten)
                    {
                        hasBitten = true;
                        int idx = caster.abilities.IndexOf(this);
                        sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: AnchorXY, secondaryId: CueBite);
                    }
                    float biteFrac = Math.Clamp((PhaseTime - travelDur) / GroundBiteDuration, 0f, 1f);
                    WireTension = 0.25f + 0.70f * biteFrac;
                }
            }
            if (PhaseTime >= shootDur)
                OnWireLatched(sim, caster);
        }

        void StepPulling(Simulation sim, Unit caster, float dt)
        {
            if (!RefreshUnitAnchor(sim, caster))
            {
                ReleaseWire(sim, caster, dismountTarget: null, boost: false);
                return;
            }
            Vector2 posXY = caster.Position;
            float posZ = CurZ;
            Vector2 velXY = VelXY;
            float velZ = VelZ;

            byte zone = ResolveZone(sim, posXY);
            float subDt = dt / PhysicsSubSteps;
            bool reachedAnchor = false;
            bool hitExterior = false;

            bool lowAnchor = IsLowAnchor(sim);
            Unit anchorUnit = AnchorUnitId >= 0 ? sim.GetUnit(AnchorUnitId) : null;
            bool pullingToEnemy = anchorUnit != null && sim.AreHostile(caster, anchorUnit);
            // Pull inside SkyReaperGrabRadius (135 u) when grappling directly onto an enemy so the grab reliably connects.
            float effectiveReleaseRadius = pullingToEnemy
                ? MathF.Min(ReleaseRadius, HeiTalents.SkyReaperGrabRadius * 0.78f)
                : ReleaseRadius;

            for (int s = 0; s < PhysicsSubSteps; s++)
            {
                float gZ = GroundAt(sim, posXY);
                Vector2 toXY = AnchorXY - posXY;
                float distXY = toXY.Length();

                if (isGroundPull)
                {
                    if (distXY <= effectiveReleaseRadius)
                    {
                        reachedAnchor = true;
                        break;
                    }
                    Vector2 uXYg = toXY / distXY;
                    float vAlongG = Vector2.Dot(velXY, uXYg);
                    if (vAlongG > 180f) hasApproachedAnchor = true;
                    if (hasApproachedAnchor && PhaseTime >= 0.14f && vAlongG < -120f && distXY < 420f)
                    {
                        reachedAnchor = true;
                        break;
                    }
                    if (vAlongG < 0f)
                    {
                        velXY += uXYg * (PullAccel * 2.15f * subDt);
                    }
                    else if (vAlongG < MaxPullSpeed)
                    {
                        float headroom = Math.Clamp((MaxPullSpeed - vAlongG) / 550f, 0f, 1f);
                        float accel = PullAccel * (0.25f + 0.75f * headroom);
                        velXY += uXYg * (accel * subDt);
                    }
                    Vector2 perpG = velXY - uXYg * vAlongG;
                    velXY -= perpG * (1f - MathF.Exp(-4.2f * subDt));
                    float spd2D = velXY.Length();
                    if (spd2D > MaxLaunchSpeed)
                        velXY *= MathF.Exp(-3.0f * subDt);

                    Vector2 nextXY = posXY + velXY * subDt;
                    if (sim.AreDashesBlockedByBuildings(caster) && sim.Nav != null && sim.Nav.IsLoaded
                        && !sim.Nav.TraceDashSegment(posXY, nextXY, out var groundWallSafe))
                    {
                        posXY = groundWallSafe;
                        velXY = Vector2.Zero;
                        reachedAnchor = true;
                        break;
                    }
                    if (IsOutsideZoneBounds(sim, nextXY, zone)
                        || (sim.Nav != null && sim.Nav.IsLoaded
                            && (IsTallBuildingWallCell(sim.Nav, nextXY) || sim.Nav.IsExterior(nextXY.X, nextXY.Y, zone))))
                    {
                        reachedAnchor = true;
                        break;
                    }
                    posXY = nextXY;
                    posZ = GroundAt(sim, posXY);
                    velZ = 0f;
                    if (Vector2.Distance(posXY, AnchorXY) <= effectiveReleaseRadius)
                    {
                        reachedAnchor = true;
                        break;
                    }
                    continue;
                }

                float aimZ = lowAnchor ? MathF.Max(AnchorZ, gZ + 45f) : MathF.Max(AnchorZ, gZ + 200f);
                float toZ = aimZ - posZ;
                float dist3D = MathF.Sqrt(distXY * distXY + toZ * toZ);

                bool close3D = pullingToEnemy
                    ? (dist3D <= effectiveReleaseRadius + 25f || (distXY <= effectiveReleaseRadius && MathF.Abs(posZ - aimZ) <= 140f))
                    : (distXY <= effectiveReleaseRadius || dist3D <= effectiveReleaseRadius + 25f);
                if (close3D)
                {
                    reachedAnchor = true;
                    break;
                }

                Vector2 uXY = toXY / dist3D;
                float uZ = toZ / dist3D;

                // 1. Real Newtonian winch tension force along the 3D rope vector (non-elastic taut arrest if moving away!).
                float vAlong = Vector2.Dot(velXY, uXY) + velZ * uZ;
                if (vAlong > 180f) hasApproachedAnchor = true;
                if (hasApproachedAnchor && PhaseTime >= 0.14f && vAlong < -120f && distXY < 420f)
                {
                    // Mid-air inertia carried Hei cleanly past the anchor — detach seamlessly instead of yo-yoing backwards.
                    reachedAnchor = true;
                    break;
                }

                if (vAlong < 0f)
                {
                    // Non-elastic taut steel cable arrest: rapidly stops outward stretch + converts momentum into a
                    // tight athletic U-whip so Hei carves smoothly around the apex instead of dead-stopping at (0,0)!
                    float arrestAccel = PullAccel * 2.15f;
                    velXY += uXY * (arrestAccel * subDt);
                    velZ += (uZ * arrestAccel + (lowAnchor ? 0f : 420f)) * subDt;
                }
                else if (vAlong < MaxPullSpeed)
                {
                    float headroom = Math.Clamp((MaxPullSpeed - vAlong) / 550f, 0f, 1f);
                    float accel = PullAccel * (0.25f + 0.75f * headroom);
                    velXY += uXY * (accel * subDt);
                    velZ += uZ * (accel * subDt);
                }

                if (!hasApproachedAnchor && vAlong < 280f)
                {
                    Vector2 flatTo = distXY > 1e-3f ? toXY / distXY : uXY;
                    Vector2 perpH = velXY - flatTo * Vector2.Dot(velXY, flatTo);
                    if (perpH.LengthSquared() < 560f * 560f)
                    {
                        sbyte side = reverseWhipSign != 0 ? reverseWhipSign : (sbyte)1;
                        Vector2 whipDir = new Vector2(-flatTo.Y, flatTo.X) * side;
                        velXY += whipDir * (5400f * subDt);
                    }
                }

                // 2. Natural aerodynamic & lateral cable drag: preserves real momentum whip-curves on mid-air chains without snapping.
                Vector2 perpXY = velXY - uXY * vAlong;
                float perpZ = velZ - uZ * vAlong;
                float latDrag = vAlong < 0f ? 0.45f : (fromAirChainShoot ? 1.85f : 3.2f);
                float latDamp = 1f - MathF.Exp(-latDrag * subDt);
                velXY -= perpXY * latDamp;
                velZ -= perpZ * (latDamp * 0.65f);

                // 3. Real downward gravity while pulling.
                velZ -= PullGravity * subDt;

                // Mild aerodynamic cap above MaxPullSpeed.
                float spd3D = MathF.Sqrt(velXY.LengthSquared() + velZ * velZ);
                if (spd3D > MaxLaunchSpeed)
                {
                    float decay = MathF.Exp(-3.0f * subDt);
                    velXY *= decay;
                    velZ *= decay;
                }

                // 4. Integrate 3D position.
                Vector2 prevSubXY = posXY;
                posXY += velXY * subDt;
                posZ += velZ * subDt;

                if (sim.AreDashesBlockedByBuildings(caster) && sim.Nav != null && sim.Nav.IsLoaded
                    && !sim.Nav.TraceDashSegment(prevSubXY, posXY, out var pullWallSafe))
                {
                    posXY = pullWallSafe;
                    velXY = Vector2.Zero;
                    reachedAnchor = true;
                    break;
                }

                // 5. Ground clearance cushion so high-anchor hooks skim cleanly above asphalt; low-anchor chains touch down cleanly.
                gZ = GroundAt(sim, posXY);
                if (lowAnchor)
                {
                    if (posZ <= gZ + 4f)
                    {
                        posZ = gZ;
                        velZ = 0f;
                        isGroundPull = true;
                    }
                }
                else if (posZ < gZ + GroundClearanceMin)
                {
                    posZ = gZ + GroundClearanceMin;
                    if (velZ < 0f) velZ = 40f;
                }

                // 6. Outer arena bounds only — zips freely across interior buildings, retaining walls, and rivers/canals!
                if (IsOutsideZoneBounds(sim, posXY, zone))
                {
                    posXY = ClampInsideZone(sim, caster.Position, posXY);
                    var inward = sim.Nav.NearestFree(posXY, zone) - posXY;
                    if (inward.LengthSquared() > 1f)
                        velXY = Vector2.Normalize(inward) * MathF.Max(velXY.Length() * 0.65f, 520f);
                    hitExterior = true;
                    break;
                }

                float postDistXY = Vector2.Distance(posXY, AnchorXY);
                bool postClose = pullingToEnemy
                    ? (postDistXY <= effectiveReleaseRadius && MathF.Abs(posZ - aimZ) <= 140f)
                    : (postDistXY <= effectiveReleaseRadius);
                if (postClose)
                {
                    reachedAnchor = true;
                    break;
                }
            }

            caster.Position = posXY;
            CurZ = posZ;
            VelXY = velXY;
            VelZ = velZ;
            WireTension = MathF.Min(1f, WireTension + 4.5f * dt);
            if (TryTriggerAirComboGrab(sim, caster))
                return;
            if (IsTowing)
                StepTow(sim, caster, dt);
            else
                TryStartTow(sim, caster);

            // Face smoothly toward the anchor while braking/curving out of a reversal, then align with flight velocity!
            Vector2 toAnchorEnd = AnchorXY - posXY;
            if (toAnchorEnd.LengthSquared() > 16f && velXY.LengthSquared() > 25f)
            {
                Vector2 flatTo = Vector2.Normalize(toAnchorEnd);
                Vector2 velDir = Vector2.Normalize(velXY);
                float vProj = Vector2.Dot(velXY, flatTo);
                float anchorBias = Math.Clamp((360f - vProj) / 720f, 0f, 1f);
                Vector2 faceVec = velDir * (1f - anchorBias) + flatTo * anchorBias;
                Simulation.Face(caster, faceVec.LengthSquared() > 1e-4f ? Vector2.Normalize(faceVec) : flatTo, instant: true);
            }
            else if (velXY.LengthSquared() > 25f)
            {
                Simulation.Face(caster, Vector2.Normalize(velXY), instant: true);
            }

            if (hitExterior)
            {
                ReleaseWire(sim, caster, dismountTarget: null, boost: false);
                return;
            }

            if (reachedAnchor || PhaseTime >= MaxPullDuration)
                ReleaseWire(sim, caster, dismountTarget: null, boost: true);
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit == owner)
                return (IsAirborne && !isGroundPull) ? MathF.Max(0f, CurZ - GroundAt(sim, owner.Position)) : 0f;
            if (IsAirComboActive && unit != null && unit.Id == AirComboTargetId)
                return MathF.Max(0f, AirComboTargetZ - GroundAt(sim, unit.Position));
            if (unit != null && TowTargetId >= 0 && unit.Id == TowTargetId)
                return MathF.Max(0f, TowZ - GroundAt(sim, unit.Position));
            if (unit != null && ThrownUnitId >= 0 && unit.Id == ThrownUnitId && unit.Knockback is KnockbackState kb && kb.Duration > 1e-4f)
            {
                float p = Math.Clamp(kb.Elapsed / kb.Duration, 0f, 1f);
                // Seamless world-Z ballistic plunge from exact airborne release Z to landing ground Z
                // (never dips over canals, stairs, or terrain steps along the path!).
                float startZ = GroundAt(sim, kb.Start) + ThrownStartHeight;
                float endZ = GroundAt(sim, kb.End);
                float worldZ = startZ + (endZ - startZ) * (p * p) + 4f * 75f * p * (1f - p);
                return MathF.Max(0f, worldZ - GroundAt(sim, unit.Position));
            }
            return 0f;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (State == HeiGrappleState.StunFall) return;
            if (State != HeiGrappleState.Idle || AirComboTargetId >= 0) CancelAndSettle(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this && State != HeiGrappleState.Idle)
                CancelAndSettle(sim, owner);
            else if (IsAirComboActive && displaced != null && displaced.Id == AirComboTargetId && source != this)
                AbortAirCombo(sim, owner, toGlide: true);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            if (IsAirComboActive || AirComboTargetId >= 0)
                AbortAirCombo(sim, caster, toGlide: false);
            ReleaseTow(sim, caster, launchBallistic: false);
            State = HeiGrappleState.Idle;
            ResetTransientFields();
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (State != HeiGrappleState.Idle || AirComboTargetId >= 0) CancelAndSettle(sim, caster);
        }

        /// <summary>Cancels an airborne W grapple without snapping the caster to ground so an airborne R/E cast stays suspended in mid-air.</summary>
        internal void CancelActiveWithoutSettle(Simulation sim, Unit caster)
        {
            if (State == HeiGrappleState.Idle && AirComboTargetId < 0) return;
            if (IsAirComboActive || AirComboTargetId >= 0)
            {
                AbortAirCombo(sim, caster, toGlide: false);
                return;
            }
            ReleaseTow(sim, caster, launchBallistic: false);
            State = HeiGrappleState.Idle;
            ResetTransientFields();
            CurZ = caster != null ? GroundAt(sim, caster.Position) : 0f;
        }

        internal Vector2 ClampAirPoint(Simulation sim, Vector2 from, Vector2 desired, Unit caster = null) =>
            StepHorizontalMove(sim, caster, from, desired, out _);

        /// <summary>Seamlessly resumes mid-air W gliding at the exact height after an airborne E dash completes.</summary>
        internal void ResumeAirGlide(Simulation sim, Unit caster, float heightAboveGround, Vector2 velXY, float velZ, byte zoneHint, ushort compHint)
        {
            if (sim == null || caster == null || !caster.IsAlive) return;
            float groundZ = GroundAt(sim, caster.Position);
            ResetTransientFields();
            StartZone = zoneHint != MapNavGrid.ZoneOutside ? zoneHint : ResolveZone(sim, caster.Position);
            StartComponent = compHint;
            State = HeiGrappleState.Gliding;
            PhaseTime = 0f;
            CurZ = groundZ + MathF.Max(20f, heightAboveGround);
            VelXY = velXY;
            VelZ = velZ;
            isGroundPull = false;
            fromAirChainShoot = false;
            WireTension = 0f;
            AnchorUnitId = -1;
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ClearThrownFields();
            airComboTargetCooldowns.Clear();
            RefillCharges(caster);
        }

        void CancelAndSettle(Simulation sim, Unit caster)
        {
            if (IsAirComboActive || AirComboTargetId >= 0)
            {
                AbortAirCombo(sim, caster, toGlide: false);
                return;
            }
            ReleaseTow(sim, caster, launchBallistic: false);
            bool wasAir = IsAirborne;
            byte savedZone = StartZone;
            ushort savedComp = StartComponent;
            State = HeiGrappleState.Idle;
            ResetTransientFields();
            if (wasAir && caster != null && caster.IsAlive)
                SettleUnitToWalkable(sim, caster, caster.Position, savedZone, savedComp);
            CurZ = caster != null ? GroundAt(sim, caster.Position) : 0f;
        }
    }
}
