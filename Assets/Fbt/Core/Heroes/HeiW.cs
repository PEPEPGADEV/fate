using System;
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

        const float MaxAnchorHeightAboveGround = 1500f;
        const float MinAnchorHeightAboveGround = 45f;
        const float MinChainTime = 0.09f;
        const float ObstacleSearchRadius = 160f;
        const float MaxGlideDuration = 2.4f;
        const float MaxSlideDuration = 0.65f;
        const float GroundClearanceMin = 28f;
        const float MaxLaunchSpeed = 2150f;
        const float MaxReleaseVelZ = 760f;
        const float GlideTurnRateRad = 5.4f; // ~310 deg/s aerodynamic air-steering toward RMB move clicks
        const int PhysicsSubSteps = 2;

        public int MaxCharges { get; set; } = 3;
        public float ChargeRestoreTime { get; set; } = 4.0f;
        public float MaxRange { get; set; } = 1450f;
        public float MinRange { get; set; } = 140f;
        public float ShootDuration { get; set; } = 0.055f;
        public float ChainShootDuration { get; set; } = 0.042f;
        public float StartPullSpeed { get; set; } = 960f;
        public float PullAccel { get; set; } = 5800f;
        public float MaxPullSpeed { get; set; } = 2050f;
        public float MaxPullDuration { get; set; } = 1.15f;
        public float ReleaseRadius { get; set; } = 175f;
        public float PullGravity { get; set; } = 980f;
        public float GlideGravity { get; set; } = 1380f;
        public float ReleaseUpBoost { get; set; } = 260f;
        public float SlideDrag { get; set; } = 4.2f;

        public int Charges { get; private set; } = 3;
        public float ChargeRestoreRemaining { get; private set; }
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
        bool hasApproachedAnchor;
        sbyte reverseWhipSign;
        bool hasGlideSteer;
        Vector2 glideSteerPoint;
        public bool HasGlideSteer => hasGlideSteer;
        public Vector2 GlideSteerPoint => glideSteerPoint;
        bool hasPostLandMove;
        Vector2 postLandMovePoint;
        Vector2 preCastVelXY;

        public bool IsAirborne =>
            State == HeiGrappleState.Shooting
            || State == HeiGrappleState.Pulling
            || State == HeiGrappleState.Gliding;

        public bool IsWireAttached =>
            State == HeiGrappleState.Shooting
            || State == HeiGrappleState.Pulling;

        public bool IsSliding => State == HeiGrappleState.Sliding;

        public override bool AimOnHudClick => true;
        public override float RangeHint => MaxRange;
        public override int BaseCombatLevel => 0;
        public override DamageKind DamageKind => DamageKind.None;
        public override bool CanBypassCooldown(Unit caster) =>
            State == HeiGrappleState.Pulling
            || State == HeiGrappleState.Shooting;
        public override (int current, int max) SlotCounter(Unit caster) => (Charges, MaxCharges);
        public override (float remaining, float total) ChargeCooldown =>
            Charges < MaxCharges ? (ChargeRestoreRemaining, ChargeRestoreTime) : (0f, 0f);

        internal override bool AffectsUnitHeight => true;
        internal override bool BypassesOrderBuffer => true;
        internal override bool PreservesMoveOnCast => true;
        internal override bool BlocksActions(Unit caster) => IsAirborne;
        internal override bool GrantsFreePathingActive(Unit caster) => IsAirborne;
        internal override bool HasSnapshotState =>
            State != HeiGrappleState.Idle || Charges != MaxCharges || ChargeRestoreRemaining > 0f;

        public float GrappleMaxRange(Unit caster) => MaxRange;

        public bool CanGrappleNow(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !Simulation.IsEffectivelyStunned(caster)
            && (State == HeiGrappleState.Pulling
                || State == HeiGrappleState.Shooting
                || (IsReady && (Charges > 0 || (sim != null && sim.Wtf))));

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
            int maxCh = Math.Max(1, (int)Kv1.Float(v, "max_charges", 3f));
            return new HeiW
            {
                CastTime = Kv1.Float(v, "custom_cast_time", 0.2f),
                Cooldown = Kv1.Float(v, "custom_cooldown", 0.25f),
                MaxCharges = maxCh,
                Charges = maxCh,
                ChargeRestoreTime = Kv1.Float(v, "charge_restore_time", 4.0f),
                MaxRange = Kv1.Float(v, "max_range", 1450f),
                MinRange = Kv1.Float(v, "min_range", 140f),
                ShootDuration = Kv1.Float(v, "shoot_duration", 0.055f),
                ChainShootDuration = Kv1.Float(v, "chain_shoot_duration", 0.042f),
                StartPullSpeed = Kv1.Float(v, "start_pull_speed", 960f),
                PullAccel = Kv1.Float(v, "pull_accel", 5800f),
                MaxPullSpeed = Kv1.Float(v, "max_pull_speed", 2050f),
                MaxPullDuration = Kv1.Float(v, "max_pull_duration", 1.15f),
                ReleaseRadius = Kv1.Float(v, "release_radius", 175f),
                PullGravity = Kv1.Float(v, "pull_gravity", 980f),
                GlideGravity = Kv1.Float(v, "glide_gravity", 1380f),
                ReleaseUpBoost = Kv1.Float(v, "release_up_boost", 260f),
                SlideDrag = Kv1.Float(v, "slide_drag", 4.2f),
            };
        }

        public static HeiW Of(Unit unit) => unit?.FindAbility<HeiW>();

        public float RefillCharges(Unit caster)
        {
            Charges = MaxCharges;
            ChargeRestoreRemaining = 0f;
            return 0f;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster)) return false;
            if (State == HeiGrappleState.Pulling || State == HeiGrappleState.Shooting)
                return true;
            if (State == HeiGrappleState.Gliding)
                return IsReady && (Charges > 0 || (sim != null && sim.Wtf));
            return base.CanUseInCurrentState(sim, caster) && (Charges > 0 || (sim != null && sim.Wtf));
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Charges > 0 || sim.Wtf;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (State == HeiGrappleState.Pulling || State == HeiGrappleState.Shooting)
                return true;
            return TryResolveAnchor(sim, caster, target, out _, out _);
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
            if (Simulation.TryDirection(caster.Position, target.Point, out var toAnchor, out _))
                Simulation.Face(caster, toAnchor, instant: true);
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (State == HeiGrappleState.Idle || caster == null || !caster.IsAlive) return false;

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

            if (order.Kind == OrderKind.Stop)
            {
                if (State == HeiGrappleState.Shooting || State == HeiGrappleState.Pulling)
                {
                    hasPostLandMove = false;
                    ReleaseWire(sim, caster, dismountTarget: null, boost: false);
                    return true;
                }
                return false;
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

                default:
                    return false;
            }
        }

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (State == HeiGrappleState.Idle || State == HeiGrappleState.Sliding) return false;
            if (caster == null || !caster.IsAlive || Simulation.IsEffectivelyStunned(caster)) return false;

            if (State == HeiGrappleState.Shooting)
            {
                handled = true;
                return true;
            }

            bool canSpendCharge = (Charges > 0 || sim.Wtf) && IsReady;
            if (State == HeiGrappleState.Gliding)
            {
                if (!canSpendCharge || !TryResolveAnchor(sim, caster, target, out var newXY, out float newZ))
                {
                    handled = false;
                    return true;
                }
                SpendCharge(sim, caster);
                StartWireShoot(sim, caster, newXY, newZ, fromAirChain: true);
                handled = true;
                return true;
            }

            // While Pulling:
            // - Clicking a NEW 3D obstacle/rooftop chains immediately in mid-air (0.0s castpoint, 100% velocity preserved!).
            // - Pressing W in open air releases the wire cleanly into ballistic flight.
            bool canChain = Charges > 0 || sim.Wtf;
            bool explicitNewObstacle = target.IsVector || IsDirectObstacleTarget(sim, target.Point);
            if (State == HeiGrappleState.Pulling && PhaseTime >= MinChainTime
                && canChain && explicitNewObstacle
                && TryResolveAnchor(sim, caster, target, out var chainXY, out float chainZ)
                && Vector2.DistanceSquared(chainXY, AnchorXY) > 110f * 110f)
            {
                SpendCharge(sim, caster);
                StartWireShoot(sim, caster, chainXY, chainZ, fromAirChain: true);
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
            if (!TryResolveAnchor(sim, caster, target, out var anchorXY, out float anchorZ))
                return;
            SpendCharge(sim, caster);
            StartWireShoot(sim, caster, anchorXY, anchorZ, fromAirChain: false);
        }

        void SpendCharge(Simulation sim, Unit caster)
        {
            if (sim.Wtf)
            {
                Charges = MaxCharges;
                ChargeRestoreRemaining = 0f;
                CooldownRemaining = 0f;
                return;
            }
            if (Charges > 0) Charges--;
            if (Charges < MaxCharges && ChargeRestoreRemaining <= 0f)
                ChargeRestoreRemaining = ChargeRestoreTime * caster.CooldownMultiplier;
            CooldownRemaining = EffectiveCooldown(caster);
        }

        void StartWireShoot(Simulation sim, Unit caster, Vector2 anchorXY, float anchorZ, bool fromAirChain)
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
            }
            else
            {
                preCastVelXY = Vector2.Zero;
                // Mid-air re-grapple: preserve 100% of live 3D velocity (VelXY, VelZ) with zero snap.
                fromAirChainShoot = true;
            }

            hasApproachedAnchor = false;
            reverseWhipSign = 0;
            hasGlideSteer = false;
            glideSteerPoint = default;
            hasPostLandMove = false;
            postLandMovePoint = default;

            caster.MoveTarget = null;
            caster.ClearBufferedOrders();
            AnchorXY = anchorXY;
            AnchorZ = anchorZ;
            State = HeiGrappleState.Shooting;
            PhaseTime = 0f;
            WireTension = 0.14f;

            float dXY = Vector2.Distance(caster.Position, anchorXY);
            float dZ = anchorZ - CurZ;
            float dist3D = MathF.Sqrt(dXY * dXY + dZ * dZ);
            ActiveShootDuration = fromAirChain
                ? Math.Clamp(dist3D / 22000f, ChainShootDuration, 0.065f)
                : Math.Clamp(dist3D / 16000f, ShootDuration, 0.082f);

            // Always turn toward the anchor when firing the wire (View turns smoothly at 1440 deg/s — zero 1-frame snap,
            // and the wire always shoots cleanly from Hei's throwing hand instead of out of his back!).
            var toAnchor = anchorXY - caster.Position;
            if (toAnchor.LengthSquared() > 1e-4f)
                Simulation.Face(caster, Vector2.Normalize(toAnchor), instant: true);

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: anchorXY, secondaryId: CueShoot);
        }

        void OnWireLatched(Simulation sim, Unit caster)
        {
            State = HeiGrappleState.Pulling;
            PhaseTime = 0f;

            float gZ = GroundAt(sim, caster.Position);
            Vector2 toXY = AnchorXY - caster.Position;
            float distXY = toXY.Length();
            float aimZ = MathF.Max(AnchorZ, gZ + 200f);
            float toZ = aimZ - CurZ;
            float dist3D = MathF.Sqrt(distXY * distXY + toZ * toZ);
            Vector2 dirXY = dist3D > 1e-3f ? toXY / dist3D : Simulation.SafeForward(caster);
            float dirZ = dist3D > 1e-3f ? toZ / dist3D : 0.25f;

            if (!fromAirChainShoot)
            {
                // Ground snap-yank: immediate high-velocity mechanical winch burst off the street toward the 3D anchor,
                // carrying stride/slide momentum smoothly and lifting diagonally upward right away!
                Vector2 carryVel = VelXY.LengthSquared() > 25f ? VelXY * 0.45f : preCastVelXY * 0.35f;
                Vector2 flatDir = distXY > 1e-3f ? toXY / distXY : Simulation.SafeForward(caster);
                VelXY = carryVel + flatDir * StartPullSpeed;
                float takeoffZ = Math.Clamp(320f + dirZ * 420f, 300f, 560f);
                VelZ = MathF.Max(VelZ, takeoffZ);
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
        }

        void ReleaseWire(Simulation sim, Unit caster, Vector2? dismountTarget, bool boost)
        {
            if (State != HeiGrappleState.Pulling && State != HeiGrappleState.Shooting)
                return;

            State = HeiGrappleState.Gliding;
            PhaseTime = 0f;
            WireTension = 0f;
            float groundZ = GroundAt(sim, caster.Position);
            float aboveGround = MathF.Max(0f, CurZ - groundZ);

            Vector2 curDir = VelXY.LengthSquared() > 25f
                ? Vector2.Normalize(VelXY)
                : Simulation.SafeForward(caster);
            float speed = VelXY.Length();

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
                // Slingshot carry-through: preserve upward speed + athletic vault lift on auto-detach so Hei soars over rooftops!
                bool autoSlingshot = !dismountTarget.HasValue;
                float minVaultZ = autoSlingshot
                    ? (aboveGround > 320f ? 210f : ReleaseUpBoost + 50f)
                    : (aboveGround > 260f ? 90f : ReleaseUpBoost);
                float liftedZ = autoSlingshot ? MathF.Max(VelZ + 110f, minVaultZ) : MathF.Max(VelZ, minVaultZ);
                VelZ = Math.Clamp(liftedZ, -260f, MaxReleaseVelZ);
                Simulation.Face(caster, launchDir, instant: true);
            }
            else
            {
                VelXY = curDir * MathF.Min(speed * 0.72f, 760f);
                VelZ = MathF.Min(VelZ, 80f);
            }

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueRelease);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Charges < MaxCharges)
            {
                if (sim.Wtf)
                {
                    Charges = MaxCharges;
                    ChargeRestoreRemaining = 0f;
                }
                else
                {
                    ChargeRestoreRemaining -= cdDt;
                    if (ChargeRestoreRemaining <= 1e-4f)
                    {
                        Charges++;
                        ChargeRestoreRemaining = Charges < MaxCharges
                            ? ChargeRestoreTime * caster.CooldownMultiplier
                            : 0f;
                    }
                }
            }
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (State == HeiGrappleState.Idle) return false;
            float stepDt = Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Dash);
            PhaseTime += stepDt;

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
                case HeiGrappleState.Sliding:
                    StepSliding(sim, caster, stepDt);
                    return false; // Grounded inertia: never blocks casting, walking, or attacks.
                default:
                    return false;
            }
        }

        void StepShooting(Simulation sim, Unit caster, float dt)
        {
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
            }
            else if (VelXY.LengthSquared() > 1f)
            {
                VelXY *= MathF.Exp(-4.0f * dt);
                caster.Position = SlideGroundPosition(sim, caster.Position, VelXY * dt);
                CurZ = GroundAt(sim, caster.Position);
            }

            float shootDur = ActiveShootDuration > 0.01f ? ActiveShootDuration : ShootDuration;
            if (PhaseTime >= shootDur)
                OnWireLatched(sim, caster);
        }

        void StepPulling(Simulation sim, Unit caster, float dt)
        {
            Vector2 posXY = caster.Position;
            float posZ = CurZ;
            Vector2 velXY = VelXY;
            float velZ = VelZ;

            byte zone = ResolveZone(sim, posXY);
            float subDt = dt / PhysicsSubSteps;
            bool reachedAnchor = false;
            bool hitExterior = false;

            for (int s = 0; s < PhysicsSubSteps; s++)
            {
                float gZ = GroundAt(sim, posXY);
                Vector2 toXY = AnchorXY - posXY;
                float distXY = toXY.Length();
                float aimZ = MathF.Max(AnchorZ, gZ + 200f);
                float toZ = aimZ - posZ;
                float dist3D = MathF.Sqrt(distXY * distXY + toZ * toZ);

                if (distXY <= ReleaseRadius || dist3D <= ReleaseRadius + 25f)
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
                    velZ += (uZ * arrestAccel + 420f) * subDt;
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
                posXY += velXY * subDt;
                posZ += velZ * subDt;

                // 5. Ground clearance cushion so low-angle hooks skim cleanly above the asphalt.
                gZ = GroundAt(sim, posXY);
                if (posZ < gZ + GroundClearanceMin)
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
                if (postDistXY <= ReleaseRadius)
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

        void StepGliding(Simulation sim, Unit caster, float dt)
        {
            VelZ -= GlideGravity * dt;
            VelXY *= MathF.Exp(-0.36f * dt);

            // Responsive aerodynamic RMB air-steering: smoothly curves flight heading toward mouse click while preserving speed!
            if (hasGlideSteer)
            {
                if (!Simulation.TryDirection(caster.Position, glideSteerPoint, out var steerDir, out double steerDist) || steerDist <= 45.0)
                {
                    hasGlideSteer = false;
                }
                else
                {
                    float speed = VelXY.Length();
                    if (speed > 40f)
                    {
                        Vector2 curDir = VelXY / speed;
                        Vector2 turned = RotateDirectionToward(curDir, steerDir, GlideTurnRateRad * dt);
                        VelXY = turned * speed;
                    }
                    else
                    {
                        VelXY = steerDir * MathF.Max(speed, caster.CurrentMoveSpeed);
                    }
                }
            }

            Vector2 nextXY = ClampInsideZone(sim, caster.Position, caster.Position + VelXY * dt);
            float nextZ = CurZ + VelZ * dt;
            float groundZ = GroundAt(sim, nextXY);

            bool walkable = sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.IsWalkablePoint(nextXY.X, nextXY.Y);
            // Glide freely over/through buildings while airborne; only settle smoothly onto walkable street near touchdown.
            if (!walkable && nextZ <= groundZ + 65f)
            {
                byte zone = ResolveZone(sim, caster.Position);
                var safe = sim.Nav.NearestFreeInComponent(nextXY, StartComponent, zone);
                if (Simulation.TryDirection(nextXY, safe, out var pushDir, out double pushDist))
                {
                    float speed = MathF.Max(VelXY.Length(), 680f);
                    float slide = MathF.Min((float)pushDist, speed * dt);
                    nextXY += pushDir * slide;
                    VelXY = Vector2.Normalize(VelXY * 0.45f + pushDir * speed * 0.55f) * (speed * 0.90f);
                    nextZ = MathF.Max(nextZ, GroundAt(sim, nextXY) + 20f);
                    walkable = sim.Nav.IsWalkablePoint(nextXY.X, nextXY.Y);
                }
            }

            caster.Position = nextXY;
            CurZ = nextZ;
            if (VelXY.LengthSquared() > 25f)
                Simulation.Face(caster, Vector2.Normalize(VelXY), instant: true);

            groundZ = GroundAt(sim, caster.Position);
            if ((CurZ <= groundZ + 4f && VelZ <= 0f && walkable) || PhaseTime >= MaxGlideDuration)
                LandWithInertia(sim, caster);
        }

        void LandWithInertia(Simulation sim, Unit caster)
        {
            if (sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = StartZone != MapNavGrid.ZoneOutside ? StartZone : ResolveZone(sim, caster.Position);
                caster.Position = sim.FindClearSpace(caster, sim.Nav.SettleDashPosition(caster.Position, caster.Position, zone, StartComponent));
            }
            CurZ = GroundAt(sim, caster.Position);
            VelZ = 0f;
            WireTension = 0f;
            PhaseTime = 0f;
            hasGlideSteer = false;

            if (hasPostLandMove)
            {
                caster.MoveTarget = postLandMovePoint;
                hasPostLandMove = false;
            }

            // Preserve 88% of touchdown horizontal speed as smooth grounded landing inertia.
            VelXY *= 0.88f;
            State = VelXY.LengthSquared() > 75f * 75f ? HeiGrappleState.Sliding : HeiGrappleState.Idle;
            if (State == HeiGrappleState.Idle) VelXY = Vector2.Zero;

            int idx = caster.abilities.IndexOf(this);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: caster.Position, secondaryId: CueLand);
        }

        void StepSliding(Simulation sim, Unit caster, float dt)
        {
            if (caster.Dash != null)
            {
                State = HeiGrappleState.Idle;
                VelXY = Vector2.Zero;
                return;
            }

            float drag = caster.Casting != null ? SlideDrag * 2.5f : SlideDrag;
            VelXY *= MathF.Exp(-drag * dt);
            float speed = VelXY.Length();

            if (caster.MoveTarget is Vector2 goal
                && Simulation.TryDirection(caster.Position, goal, out var moveDir, out _))
            {
                Vector2 targetVel = moveDir * speed;
                VelXY = Vector2.Lerp(VelXY, targetVel, MathF.Min(1f, 6.0f * dt));
                speed = VelXY.Length();
                float excess = speed - caster.CurrentMoveSpeed;
                if (excess <= 24f || PhaseTime >= MaxSlideDuration)
                {
                    State = HeiGrappleState.Idle;
                    VelXY = Vector2.Zero;
                    CurZ = GroundAt(sim, caster.Position);
                    return;
                }
                Vector2 excessDelta = (VelXY / speed) * (excess * dt);
                caster.Position = SlideGroundPosition(sim, caster.Position, excessDelta);
                CurZ = GroundAt(sim, caster.Position);
                return;
            }

            if (speed <= 45f || PhaseTime >= MaxSlideDuration)
            {
                State = HeiGrappleState.Idle;
                VelXY = Vector2.Zero;
                CurZ = GroundAt(sim, caster.Position);
                return;
            }

            Vector2 prevPos = caster.Position;
            caster.Position = SlideGroundPosition(sim, caster.Position, VelXY * dt);
            CurZ = GroundAt(sim, caster.Position);

            if (Vector2.DistanceSquared(prevPos, caster.Position) < 1f)
            {
                State = HeiGrappleState.Idle;
                VelXY = Vector2.Zero;
                return;
            }
            if (caster.Casting == null && VelXY.LengthSquared() > 25f)
                Simulation.Face(caster, Vector2.Normalize(VelXY), instant: true);
        }

        internal override float UnitHeight(Simulation sim, Unit owner, Unit unit)
        {
            if (unit != owner || !IsAirborne) return 0f;
            return MathF.Max(0f, CurZ - GroundAt(sim, owner.Position));
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (State != HeiGrappleState.Idle) CancelAndSettle(sim, caster);
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this && State != HeiGrappleState.Idle)
                CancelAndSettle(sim, owner);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            State = HeiGrappleState.Idle;
            ResetTransientFields();
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (State != HeiGrappleState.Idle) CancelAndSettle(sim, caster);
        }

        static Vector2 RotateDirectionToward(Vector2 current, Vector2 target, float maxRadians)
        {
            float dot = Math.Clamp(Vector2.Dot(current, target), -1f, 1f);
            float cross = current.X * target.Y - current.Y * target.X;
            float angle = MathF.Atan2(cross, dot);
            if (MathF.Abs(angle) <= maxRadians)
                return target;
            float step = angle >= 0f ? maxRadians : -maxRadians;
            float cos = MathF.Cos(step);
            float sin = MathF.Sin(step);
            return Vector2.Normalize(new Vector2(current.X * cos - current.Y * sin, current.X * sin + current.Y * cos));
        }

        void CancelAndSettle(Simulation sim, Unit caster)
        {
            bool wasAir = IsAirborne;
            State = HeiGrappleState.Idle;
            ResetTransientFields();
            if (wasAir && caster != null && caster.IsAlive && sim.Nav != null && sim.Nav.IsLoaded)
            {
                byte zone = StartZone != MapNavGrid.ZoneOutside ? StartZone : ResolveZone(sim, caster.Position);
                caster.Position = sim.FindClearSpace(caster, sim.Nav.SettleDashPosition(caster.Position, caster.Position, zone, StartComponent));
            }
            CurZ = caster != null ? GroundAt(sim, caster.Position) : 0f;
        }
    }
}
