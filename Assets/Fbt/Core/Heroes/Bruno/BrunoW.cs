using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoWPhase : byte
    {
        None = 0,
        Approaching = 1,
        Grabbing = 2,
        Riding = 3,
        Kicking = 4,
    }

    /// <summary>Hidden sub-form on slot W right after laying a zipper track so pressing W immediately starts the ride.</summary>
    public sealed class BrunoWRecast : Ability
    {
        public BrunoW Source { get; internal set; }
        internal override bool IsHiddenSlot(Unit caster) => true;
        public override bool AimOnHudClick => false;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override int BaseCombatLevel => Source != null ? Source.CombatLevel : 1;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (Source != null && Source.CanRecastRide(caster) && Source.RecastWindow > 0f)
            {
                remainingSeconds = Math.Max(0f, Source.RecastRemaining);
                return Math.Clamp(remainingSeconds / Source.RecastWindow, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Source != null && Source.CanRecastRide(caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Source?.TryStartRideFromRecast(sim, caster);
        }
    }

    /// <summary>Hidden sub-form on slot Q while riding the W zipper track: immediately lunges forward with a sweeping kick.</summary>
    public sealed class BrunoWRideKick : Ability
    {
        public BrunoW Source { get; internal set; }
        internal override bool IsHiddenSlot(Unit caster) => true;
        public override bool AimOnHudClick => false;
        internal override bool BypassesOrderBuffer => true;
        public override DamageKind DamageKind => DamageKind.Magical;
        public override int BaseCombatLevel => Source != null ? Source.CombatLevel : 1;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Source != null && Source.CanTriggerMidRideChoice(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Source != null && Source.CanTriggerMidRideChoice(caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Source?.TriggerKickFromRide(sim, caster);
        }
    }

    /// <summary>Hidden sub-form on slot W while riding the W zipper track: sharply reverses direction back along the zipper.</summary>
    public sealed class BrunoWRideReverse : Ability
    {
        public BrunoW Source { get; internal set; }
        internal override bool IsHiddenSlot(Unit caster) => true;
        public override bool AimOnHudClick => false;
        internal override bool BypassesOrderBuffer => true;
        public override int BaseCombatLevel => Source != null ? Source.CombatLevel : 1;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Source != null && Source.CanReverseMidRide(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Source != null && Source.CanReverseMidRide(caster);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Source?.TriggerReverseFromRide(sim, caster);
        }
    }

    /// <summary>
    /// Bruno Bucciarati W — Zipper Glide:
    /// Sticky Fingers slams the ground to lay a fixed-length zipper track from Bruno's current position in the aimed direction for 10 s,
    /// and Bruno immediately grabs the pull tab to dash rapidly along it.
    /// At any moment during the dash, Bruno can press Q to kick forward off the zipper (LVL 1 damage + knockup + root, no stun)
    /// or W to sharply reverse back; reaching the end of the track without pressing Q ends the ride cleanly without kicking.
    /// While the zipper stays on the ground, clicking it (RMB by default, or A-click if enabled in Settings) rides it again.
    /// After MaxRides rides along the same zipper track (default 2: initial cast + 1 ground ride), the track disappears.
    /// </summary>
    public sealed class BrunoW : Ability, IGroundZoneInteractAbility
    {
        public const string Name = "bruno_w";

        public const int CueTrackLaid = 1;
        public const int CueTrackExpired = 2;
        public const int CueRideStart = 3;
        public const int CueRideReverse = 4;
        public const int CueKickLaunch = 5;
        public const int CueKickHit = 6;

        const float GrabWindupDuration = 0.14f;
        const float InitialReverseGrace = 0.10f;

        public int CombatLevel { get; set; } = 1;
        public float CastRange { get; set; } = 1050f;
        public float TrackLength { get; set; } = 1050f;
        public float TrackDuration { get; set; } = 10.0f;
        public int MaxRides { get; set; } = 2;
        public float ClickRadius { get; set; } = 95f;
        public float GrabRange { get; set; } = 160f;
        public float RecastWindow { get; set; } = 2.2f;
        public float RideCooldown { get; set; } = 0.9f;
        public float PostRideQLockoutDuration { get; set; } = 0.20f;
        public float DashSpeed { get; set; } = 2150f;
        public float ReverseCooldown { get; set; } = 0.22f;
        public int MaxReverses { get; set; } = 2;
        public float KickDashDistance { get; set; } = 260f;
        public float KickDashSpeed { get; set; } = 1500f;
        public float KickRadius { get; set; } = 180f;
        public float KickRange { get; set; } = 215f;
        public float KickDamageMultiplier { get; set; } = 1.45f;
        public float KickKnockbackDistance { get; set; } = 130f;
        public float KickKnockbackDuration { get; set; } = 0.90f;
        public float KickKnockbackHeight { get; set; } = 290f;
        public float KickStunDuration { get; set; } = 0.95f;
        public float KickAnimDuration { get; set; } = 0.58f;

        public BrunoWRecast RecastForm { get; internal set; }
        public BrunoWRideKick RideKickForm { get; internal set; }
        public BrunoWRideReverse RideReverseForm { get; internal set; }

        public bool TrackActive { get; internal set; }
        public int TrackId { get; internal set; }
        public Vector2 TrackStart { get; internal set; }
        public Vector2 TrackEnd { get; internal set; }
        public float TrackRemaining { get; internal set; }
        public int TrackRidesUsed { get; internal set; }
        public bool TrackIsOpen { get; internal set; }
        public float TrackSliderU { get; internal set; }

        public BrunoWPhase Phase { get; internal set; }
        public float PhaseRemaining { get; internal set; }
        public bool RideForward { get; internal set; } = true;
        public Vector2 RideDirection { get; internal set; } = Vector2.UnitX;
        public Vector2 PendingGrabPoint { get; internal set; }
        public float RecastRemaining { get; internal set; }
        public float RideCooldownRemaining { get; internal set; }
        public float PostRideQLockoutRemaining { get; internal set; }
        public float ReverseCooldownRemaining { get; internal set; }
        public int ReversesUsed { get; internal set; }
        public bool KickHitApplied { get; internal set; }

        public static BrunoW Of(Unit unit) => unit?.FindAbility<BrunoW>();

        public static BrunoW FromData()
        {
            var raw = HeroData.Ability(Name);
            var values = Kv1.Block(raw, "AbilityValues");
            float F(string key, float def) => Kv1.Float(values, key, def);
            return new BrunoW
            {
                CombatLevel = Math.Clamp((int)Kv1.Float(raw, "CombatLevel", F("combat_level", 1f)), 0, 5),
                CastTime = F("custom_cast_time", 0.22f),
                Cooldown = F("custom_cooldown", 12.0f),
                CastRange = Math.Max(120f, F("cast_range", 1050f)),
                TrackLength = Math.Max(300f, F("track_length", 1050f)),
                TrackDuration = Math.Max(2f, F("track_duration", 10.0f)),
                MaxRides = Math.Clamp((int)F("max_rides", 2f), 1, 16),
                ClickRadius = Math.Max(60f, F("click_radius", 95f)),
                GrabRange = Math.Max(80f, F("grab_range", 160f)),
                RecastWindow = Math.Max(0.4f, F("recast_window", 2.2f)),
                RideCooldown = Math.Max(0.2f, F("ride_cooldown", 0.9f)),
                PostRideQLockoutDuration = Math.Clamp(F("post_ride_q_lockout", 0.20f), 0f, 1.0f),
                DashSpeed = Math.Max(600f, F("dash_speed", 2150f)),
                ReverseCooldown = Math.Max(0.08f, F("reverse_cooldown", 0.22f)),
                MaxReverses = Math.Clamp((int)F("max_reverses", 2f), 1, 6),
                KickDashDistance = Math.Max(80f, F("kick_dash_distance", 260f)),
                KickDashSpeed = Math.Max(400f, F("kick_dash_speed", 1500f)),
                KickRadius = Math.Max(80f, F("kick_radius", 180f)),
                KickRange = Math.Max(100f, F("kick_range", 215f)),
                KickDamageMultiplier = Math.Max(0f, F("kick_damage_multiplier", 1.45f)),
                KickKnockbackDistance = Math.Max(0f, F("kick_knockback_distance", 130f)),
                KickKnockbackDuration = Math.Max(0.10f, F("kick_knockback_duration", 0.90f)),
                KickKnockbackHeight = Math.Max(0f, F("kick_knockback_height", 290f)),
                KickStunDuration = Math.Max(0f, F("kick_stun_duration", 0.95f)),
                KickAnimDuration = Math.Max(0.20f, F("kick_anim_duration", 0.58f)),
            };
        }

        public float EffectiveTrackLength(Unit caster) =>
            TrackLength + (BrunoTalents.HasSwiftZipperGlide(caster) ? BrunoTalents.SwiftGlideWTrackLengthBonus : 0f);

        public float EffectiveDashSpeed(Unit caster) =>
            DashSpeed + (BrunoTalents.HasSwiftZipperGlide(caster) ? BrunoTalents.SwiftGlideWDashSpeedBonus : 0f);

        public float EffectiveKickDamageMultiplier(Unit caster) =>
            KickDamageMultiplier + (BrunoTalents.HasSwiftZipperGlide(caster) ? BrunoTalents.SwiftGlideWKickAgiBonus : 0f);

        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override float RangeHint => TrackLength;
        public override float RangeHintFor(Unit caster) => EffectiveTrackLength(caster);
        public override bool AimOnHudClick => true;
        internal override bool PreservesAirArcOnWallHit => true;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (TrackActive && TrackDuration > 0f)
            {
                remainingSeconds = Math.Max(0f, TrackRemaining);
                return Math.Clamp(remainingSeconds / TrackDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public bool CanRecastRide(Unit caster) =>
            TrackActive && RecastRemaining > 0f
            && Phase == BrunoWPhase.None
            && RideCooldownRemaining <= 0f
            && CanInitiateRide(caster);

        public bool CanTriggerMidRideChoice(Unit caster) =>
            caster != null && caster.IsAlive
            && (Phase == BrunoWPhase.Riding || Phase == BrunoWPhase.Grabbing)
            && !caster.IsHiddenFromMap && !caster.IsAnchored
            && !Simulation.IsEffectivelyStunned(caster);

        public bool CanReverseMidRide(Unit caster) =>
            CanTriggerMidRideChoice(caster)
            && ReverseCooldownRemaining <= 0f
            && ReversesUsed < MaxReverses;

        public bool CanInitiateRide(Unit caster) =>
            caster != null && caster.IsAlive && TrackActive
            && TrackRidesUsed < MaxRides
            && (Phase == BrunoWPhase.None || Phase == BrunoWPhase.Approaching)
            && RideCooldownRemaining <= 0f
            && !caster.IsHiddenFromMap && !caster.IsHiddenByItem
            && !Simulation.IsEffectivelyStunned(caster)
            && !caster.IsAnchored && !caster.IsComboProtected
            && !BrunoStandBarrier.IsHolding(caster)
            && BrunoE.Of(caster)?.IsDashing != true
            && (BrunoT.Of(caster)?.Phase ?? BrunoTPhase.None) == BrunoTPhase.None
            && (BrunoTArrivederci.Of(caster)?.Phase ?? BrunoArrivederciPhase.None) == BrunoArrivederciPhase.None
            && BrunoCombo.Of(caster)?.IsControllingStand != true
            && (BrunoD.Of(caster)?.Phase is null or BrunoZipperPhase.None or BrunoZipperPhase.Approaching);

        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
        {
            if (Phase == BrunoWPhase.Riding || Phase == BrunoWPhase.Grabbing)
            {
                if (slot is BrunoQ && RideKickForm != null) return RideKickForm;
                if (slot == this && RideReverseForm != null) return RideReverseForm;
            }
            return null;
        }

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (Phase == BrunoWPhase.Grabbing || Phase == BrunoWPhase.Riding)
            {
                if (order.Kind == OrderKind.Cast && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count)
                {
                    var slotAb = caster.abilities[order.AbilityIndex];
                    if (slotAb is BrunoQ || slotAb == this) return false;
                }
                return order.Kind != OrderKind.Aim;
            }
            if (PostRideQLockoutRemaining > 0f && Phase == BrunoWPhase.None
                && !BrunoD.IsHiddenInside(caster)
                && order.Kind == OrderKind.Cast && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count
                && caster.abilities[order.AbilityIndex] is BrunoQ)
                return true;
            return false;
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (Phase != BrunoWPhase.Riding && Phase != BrunoWPhase.Grabbing) return false;
            if (order.Kind != OrderKind.Cast || order.AbilityIndex < 0 || order.AbilityIndex >= caster.abilities.Count)
                return false;

            var slotAb = caster.abilities[order.AbilityIndex];
            if (slotAb is BrunoQ)
                return TriggerKickFromRide(sim, caster);
            if (slotAb == this)
                return TriggerReverseFromRide(sim, caster);
            return false;
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (Phase == BrunoWPhase.Approaching)
            {
                if (order.Kind == OrderKind.Cast && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count
                    && sim != null && sim.ActiveForm(caster, order.AbilityIndex).AllowsMovementDuringCastFor(caster))
                    return false;
                if (order.Kind == OrderKind.Move || order.Kind == OrderKind.Stop
                    || order.Kind == OrderKind.AttackMove || order.Kind == OrderKind.Cast)
                {
                    Phase = BrunoWPhase.None;
                    PhaseRemaining = 0f;
                }
            }
            return false;
        }

        // IGroundZoneInteractAbility: RMB by default (or A-click via its own Settings toggle) anywhere along the 10 s zipper track to grab & dash along it!
        bool IGroundZoneInteractAbility.UsesAttackMoveInteract(Unit owner) => false;
        bool IGroundZoneInteractAbility.UsesUserInteractSetting(Unit owner) => true;
        GroundZoneInteractPreference IGroundZoneInteractAbility.UserInteractPreference(Unit owner) => GroundZoneInteractPreference.Track;

        bool IGroundZoneInteractAbility.TryGetInteractiveZone(Unit owner, out Vector2 center, out float radius, out float maxClickRange)
        {
            if (CanInitiateRide(owner))
            {
                center = ClosestPointOnSegment(owner.Position, TrackStart, TrackEnd, out _);
                radius = ClickRadius;
                maxClickRange = 0f;
                return true;
            }
            center = default;
            radius = 0f;
            maxClickRange = 0f;
            return false;
        }

        bool IGroundZoneInteractAbility.MatchesInteractiveZone(Unit owner, Vector2 point)
        {
            if (!CanInitiateRide(owner)) return false;
            var closest = ClosestPointOnSegment(point, TrackStart, TrackEnd, out _);
            return Vector2.DistanceSquared(point, closest) <= ClickRadius * ClickRadius;
        }

        float IGroundZoneInteractAbility.InteractiveZoneDistanceSq(Unit owner, Vector2 point)
        {
            if (!CanInitiateRide(owner)) return float.PositiveInfinity;
            var closest = ClosestPointOnSegment(point, TrackStart, TrackEnd, out _);
            float dSq = Vector2.DistanceSquared(point, closest);
            return dSq <= ClickRadius * ClickRadius ? dSq : float.PositiveInfinity;
        }

        int IGroundZoneInteractAbility.GetInteractiveZones(Unit owner, Span<Vector4> zones)
        {
            if (!CanInitiateRide(owner) || zones.Length == 0) return 0;
            int samples = Math.Min(7, zones.Length);
            for (int i = 0; i < samples; i++)
            {
                float t = samples == 1 ? 0.5f : i / (float)(samples - 1);
                var pt = Vector2.Lerp(TrackStart, TrackEnd, t);
                zones[i] = new Vector4(pt.X, pt.Y, 12f, ClickRadius);
            }
            return samples;
        }

        bool IGroundZoneInteractAbility.TryInteractGroundZone(Simulation sim, Unit owner, Vector2 point)
        {
            if (sim == null || !CanInitiateRide(owner) || !Simulation.CanMoveOrInteract(owner)) return false;
            var clickedOnSeg = ClosestPointOnSegment(point, TrackStart, TrackEnd, out float clickT);
            float hitR = ClickRadius + 10f;
            if (Vector2.DistanceSquared(point, clickedOnSeg) > hitR * hitR) return false;

            // Cancel any pending BrunoD approach cleanly before grabbing the W zipper track.
            var d = BrunoD.Of(owner);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, owner);

            StartApproachOrGrab(sim, owner, point, clickT);
            return true;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (Phase != BrunoWPhase.None) return false;
            var q = BrunoQ.Of(caster);
            if (q != null && q.Phase != BrunoQPhase.None) return false;
            var r = BrunoR.Of(caster);
            if (r != null && r.Phase != BrunoRPhase.None) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase != BrunoZipperPhase.None && d.Phase != BrunoZipperPhase.Approaching) return false;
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
            var standCtrl = BrunoStandController.Of(caster);
            return standCtrl == null || !standCtrl.IsStandStunned(sim);
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, caster);

            var target = caster.CastTarget;
            ResolveTrackSegment(sim, caster, target.Point, out var startSpot, out _, out var dir);
            Simulation.Face(caster, dir, instant: true);

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null)
            {
                var standPos = standCtrl.ClampToLeash(caster, startSpot + dir * 56f);
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    standPos = sim.SettleOnNav(sim.ClampBlink(caster.Position, standPos));
                float hold = Math.Max(0.42f, CastTimeFor(caster) + 0.30f);
                standCtrl.SummonOrCommandStand(sim, caster, standPos, dir,
                    BrunoStandAction.SlamGround, actionDuration: CastTimeFor(caster) + 0.55f, holdDuration: hold);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, caster);

            ResolveTrackSegment(sim, caster, target.Point, out var startSpot, out var endSpot, out var dir);
            Simulation.Face(caster, dir, instant: true);

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null)
            {
                var standPos = standCtrl.ClampToLeash(caster, startSpot + dir * 56f);
                if (sim.Nav != null && sim.Nav.IsLoaded)
                    standPos = sim.SettleOnNav(sim.ClampBlink(caster.Position, standPos));
                standCtrl.SummonOrCommandStand(sim, caster, standPos, dir,
                    BrunoStandAction.SlamGround, actionDuration: 0.52f, holdDuration: 0.36f);
            }

            TrackActive = true;
            TrackId = TrackId >= 30000 ? 1 : TrackId + 1;
            TrackStart = startSpot;
            TrackEnd = endSpot;
            TrackRemaining = TrackDuration;
            TrackRidesUsed = 0;
            TrackIsOpen = false;
            TrackSliderU = 0.06f;
            RecastRemaining = 0f;
            RideCooldownRemaining = 0f;

            EmitCue(sim, caster, CueTrackLaid, startSpot);

            // Immediately latch onto the newly laid zipper and dash along it (no separate W recast).
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearBufferedOrders();
            RideForward = true;
            RideDirection = dir;
            PendingGrabPoint = startSpot;
            ReversesUsed = 0;
            ReverseCooldownRemaining = InitialReverseGrace;
            KickHitApplied = false;
            BeginRidingDash(sim, caster, emitRideStartCue: false);
        }

        internal bool TryStartRideFromRecast(Simulation sim, Unit caster)
        {
            if (sim == null || !CanRecastRide(caster) || !Simulation.CanAct(caster)) return false;
            var d = BrunoD.Of(caster);
            if (d != null && d.Phase == BrunoZipperPhase.Approaching)
                d.CancelActive(sim, caster);

            RecastRemaining = 0f;
            StartApproachOrGrab(sim, caster, TrackStart, clickT: 0f);
            return true;
        }

        bool PickRideForward(float casterT)
        {
            // Near either tip (<= 0.15 / >= 0.85), always ride away from that tip so Bruno never does a tiny stub hop.
            // Anywhere in the middle (e.g. after a mid-ride WQ kick), alternate against the previous RideForward so
            // consecutive rides always pull the zipper back-and-forth without repeating direction or flipping the visual spine.
            if (casterT <= 0.15f) return true;
            if (casterT >= 0.85f) return false;
            return !RideForward;
        }

        void StartApproachOrGrab(Simulation sim, Unit caster, Vector2 clickPoint, float clickT)
        {
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();

            var nearestOnSeg = ClosestWalkablePointOnTrack(sim, caster.Position, out float casterT);
            float distSq = Vector2.DistanceSquared(caster.Position, nearestOnSeg);

            if (distSq <= GrabRange * GrabRange && CanGrabAcrossTerrain(sim, caster.Position, nearestOnSeg))
            {
                BeginGrabbing(sim, caster, nearestOnSeg, PickRideForward(casterT));
            }
            else if (sim.IssueMove(caster, nearestOnSeg) && caster.MoveTarget.HasValue)
            {
                // Walk to whichever point on the track is closest to Bruno; commit ride direction only when grabbing so
                // repeated clicks or cancelled approaches never clobber the previous RideForward.
                PendingGrabPoint = nearestOnSeg;
                Phase = BrunoWPhase.Approaching;
                PhaseRemaining = 0f;
            }
            else
            {
                ResetRidePhase();
            }
        }

        static bool CanGrabAcrossTerrain(Simulation sim, Vector2 from, Vector2 to) =>
            sim == null || sim.Nav == null || !sim.Nav.IsLoaded || sim.Nav.TraceDashSegment(from, to, out _);

        void BeginGrabbing(Simulation sim, Unit caster, Vector2 grabPoint, bool goForward)
        {
            caster.MoveTarget = null;
            caster.AttackWardId = -1;
            caster.AttackSwingRemaining = 0f;
            caster.ClearPendingCast();
            caster.ClearPendingItem();
            caster.ClearBufferedOrders();

            var dest = goForward ? TrackEnd : TrackStart;
            var dir = Simulation.SafeDirection(grabPoint, dest,
                Simulation.SafeDirection(TrackStart, TrackEnd, caster.Facing, out _), out _);

            Phase = BrunoWPhase.Grabbing;
            PhaseRemaining = GrabWindupDuration;
            RideForward = goForward;
            TrackIsOpen = !TrackIsOpen;
            RideDirection = dir;
            PendingGrabPoint = grabPoint;
            RecastRemaining = 0f;
            PostRideQLockoutRemaining = 0f;
            ReversesUsed = 0;
            ReverseCooldownRemaining = 0f;
            KickHitApplied = false;

            Simulation.Face(caster, dir, instant: true);
        }

        void BeginRidingDash(Simulation sim, Unit caster, bool emitRideStartCue = true, bool toggleOpenState = true)
        {
            if (!TrackActive || caster == null || !caster.IsAlive)
            {
                ResetRidePhase();
                return;
            }

            var dest = RideForward ? TrackEnd : TrackStart;
            var dir = Simulation.SafeDirection(caster.Position, dest, RideDirection, out double dist);
            RideDirection = dir;
            Simulation.Face(caster, dir, instant: true);
            UpdateSliderFromUnit(caster.Position);
            TrackRidesUsed++;

            if (dist < 42.0)
            {
                RideCooldownRemaining = RideCooldown;
                PostRideQLockoutRemaining = PostRideQLockoutDuration;
                ResetRidePhase();
                ExpireTrackIfExhausted(sim, caster);
                return;
            }

            // Toggle open/closed visual state when launching straight from Execute (Grabbing already committed it).
            if (toggleOpenState)
                TrackIsOpen = !TrackIsOpen;
            Phase = BrunoWPhase.Riding;
            PhaseRemaining = 0f;
            PostRideQLockoutRemaining = 0f;

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float dashSpd = EffectiveDashSpeed(caster);
            var dp = DashParams.Default(72f);
            dp.Level = lvl;
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.NoUnitHits = true;
            dp.Duration = (float)dist / dashSpd + 0.15f;
            dp.TerrainMode = DashTerrainMode.Stop;
            sim.StartDash(caster, this, dest, dashSpd, dp);
            if (!IsOwnDash(caster))
            {
                SettleIfOffNav(sim, caster);
                ResetRidePhase();
                ExpireTrackIfExhausted(sim, caster);
                return;
            }
            if (emitRideStartCue)
                EmitCue(sim, caster, CueRideStart, caster.Position);
        }

        internal bool TriggerKickFromRide(Simulation sim, Unit caster)
        {
            if (sim == null || !CanTriggerMidRideChoice(caster)) return false;
            if (Phase == BrunoWPhase.Grabbing)
                TrackRidesUsed++;
            if (IsOwnDash(caster)) caster.Dash = null;
            BeginKick(sim, caster);
            return true;
        }

        internal bool TriggerReverseFromRide(Simulation sim, Unit caster)
        {
            if (sim == null || !CanReverseMidRide(caster) || !TrackActive) return false;
            RideForward = !RideForward;
            ReversesUsed++;
            ReverseCooldownRemaining = ReverseCooldown;
            TrackIsOpen = !TrackIsOpen;

            var dest = RideForward ? TrackEnd : TrackStart;
            var dir = Simulation.SafeDirection(caster.Position, dest, -RideDirection, out double dist);
            RideDirection = dir;
            Simulation.Face(caster, dir, instant: true);
            UpdateSliderFromUnit(caster.Position);

            if (Phase == BrunoWPhase.Grabbing)
            {
                EmitCue(sim, caster, CueRideReverse, caster.Position);
                return true;
            }

            if (IsOwnDash(caster)) caster.Dash = null;

            if (dist < 36.0)
            {
                SettleIfOffNav(sim, caster);
                RideCooldownRemaining = RideCooldown;
                PostRideQLockoutRemaining = PostRideQLockoutDuration;
                ResetRidePhase();
                EmitCue(sim, caster, CueRideReverse, caster.Position);
                ExpireTrackIfExhausted(sim, caster);
                return true;
            }

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            float dashSpd = EffectiveDashSpeed(caster);
            var dp = DashParams.Default(72f);
            dp.Level = lvl;
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.NoUnitHits = true;
            dp.Duration = (float)dist / dashSpd + 0.15f;
            dp.TerrainMode = DashTerrainMode.Stop;
            sim.StartDash(caster, this, dest, dashSpd, dp);
            if (!IsOwnDash(caster))
            {
                SettleIfOffNav(sim, caster);
                ResetRidePhase();
                ExpireTrackIfExhausted(sim, caster);
                return false;
            }
            EmitCue(sim, caster, CueRideReverse, caster.Position);
            return true;
        }

        void BeginKick(Simulation sim, Unit caster)
        {
            ExpireTrackIfExhausted(sim, caster);
            Phase = BrunoWPhase.Kicking;
            PhaseRemaining = KickAnimDuration;
            RideCooldownRemaining = RideCooldown;
            KickHitApplied = false;

            var dir = Simulation.SafeForwardOr(RideDirection, caster.Facing);
            RideDirection = dir;
            Simulation.Face(caster, dir, instant: true);

            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            var dest = caster.Position + dir * KickDashDistance;
            var dp = DashParams.Default(92f);
            dp.Level = lvl;
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.StopOnHit = true;
            dp.Duration = KickDashDistance / KickDashSpeed + 0.12f;
            dp.TerrainMode = DashTerrainMode.Stop;
            sim.StartDash(caster, this, dest, KickDashSpeed, dp);
            EmitCue(sim, caster, CueKickLaunch, caster.Position);

            if (!IsOwnDash(caster))
            {
                SettleIfOffNav(sim, caster);
                // Still perform the sweeping front kick if pressed right up against a wall.
                ApplyKickSweep(sim, caster, skipUnitId: -1);
                KickHitApplied = true;
                ResetRidePhase();
            }
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) =>
            Phase == BrunoWPhase.Kicking && caster != null && target != null
                ? sim.EstimateHitDamage(caster, target, caster.Agility * EffectiveKickDamageMultiplier(caster), magical: true)
                : 0f;

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (Phase != BrunoWPhase.Kicking || target == null) return;
            ApplyKickHitToUnit(sim, caster, target, defenseAlreadyResolved: true);
            ApplyKickSweep(sim, caster, skipUnitId: target.Id);
            KickHitApplied = true;
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            if (Phase == BrunoWPhase.Riding)
            {
                UpdateSliderFromUnit(caster.Position);
                RideCooldownRemaining = RideCooldown;
                PostRideQLockoutRemaining = PostRideQLockoutDuration;
                ResetRidePhase();
                ExpireTrackIfExhausted(sim, caster);
                return;
            }

            if (Phase == BrunoWPhase.Kicking)
            {
                if ((reason == DashEnd.Completed || reason == DashEnd.Duration) && !KickHitApplied)
                {
                    ApplyKickSweep(sim, caster, skipUnitId: -1);
                    KickHitApplied = true;
                }
                ResetRidePhase();
            }
        }

        bool IsOwnDash(Unit caster) =>
            caster != null && caster.Dash != null && caster.Dash.AbilityIndex == caster.abilities.IndexOf(this);

        void ApplyKickSweep(Simulation sim, Unit caster, int skipUnitId)
        {
            var dir = Simulation.SafeForwardOr(RideDirection, caster.Facing);
            var hitCenter = caster.Position + dir * Math.Min(105f, KickRange * 0.5f);
            float rSq = KickRadius * KickRadius;
            int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
            int skipPartnerId = skipUnitId >= 0 && sim.GetUnit(skipUnitId) is Unit skipped
                ? (sim.GetSharedHealthPartner(skipped)?.Id ?? -1)
                : -1;
            var units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Id == skipUnitId || u.Id == skipPartnerId || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                var seen = sim.SeenPosition(caster, u);
                if (Vector2.DistanceSquared(hitCenter, seen) > rSq) continue;
                float estDmg = sim.EstimateHitDamage(caster, u, caster.Agility * EffectiveKickDamageMultiplier(caster), magical: true);
                var def = sim.ResolveDefense(u, lvl, dir, hitCenter, canParry: true, out _, blockedDamage: estDmg, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;
                ApplyKickHitToUnit(sim, caster, u, defenseAlreadyResolved: true);
            }
        }

        void ApplyKickHitToUnit(Simulation sim, Unit caster, Unit target, bool defenseAlreadyResolved)
        {
            if (!sim.IsAuthority || target == null || !target.IsAlive) return;
            float kickMult = EffectiveKickDamageMultiplier(caster);
            if (!defenseAlreadyResolved)
            {
                int lvl = Simulation.BoostCombatLevel(caster, CombatLevel, out int clampDelta);
                var dir = Simulation.SafeDirection(caster.Position, target.Position, RideDirection, out _);
                float estDmg = sim.EstimateHitDamage(caster, target, caster.Agility * kickMult, magical: true);
                var def = sim.ResolveDefense(target, lvl, dir, caster.Position, canParry: true, out _, blockedDamage: estDmg, attackerAbility: this, attacker: caster, attackLevelClampDelta: clampDelta);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;
            }

            float dmg = caster.Agility * kickMult;
            float dealt = dmg > 0f ? sim.ApplyMagicalDamage(caster, target, dmg, isDirect: false) : 0f;
            if (dmg > 0f && sim.WasHitCountered(caster, target, dealt)) return;

            if (target.IsAlive)
                BrunoZipperMarkModifier.ApplyMarks(sim, caster, target, 1);

            EmitCue(sim, caster, CueKickHit, target.Position);

            if (!target.IsAlive || target.Kind == UnitKind.Ward) return;
            if (target.IsComboProtected || target.IsComboAnchored || target.IsAnchored || target.IsProtected
                || (target.Casting != null && target.Casting.IsCombo)) return;

            var kbDir = Simulation.SafeDirection(caster.Position, target.Position, RideDirection, out _);
            if (KickKnockbackDistance > 0f && !sim.IsKnockbackBlocked(target, caster))
                sim.ApplyKnockback(target, caster, kbDir, KickKnockbackDistance, KickKnockbackDuration, KickKnockbackHeight, isDirect: false, source: this);

            if (KickStunDuration > 0f && !Simulation.IgnoresActiveStun(target) && !ReactionCharmModifier.IsStunGuarded(target))
                sim.ApplyModifier<RootModifier>(target, caster, KickStunDuration);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (RecastRemaining > 0f)
                RecastRemaining = Math.Max(0f, RecastRemaining - dt);
            if (RideCooldownRemaining > 0f)
                RideCooldownRemaining = Math.Max(0f, RideCooldownRemaining - dt);
            if (PostRideQLockoutRemaining > 0f)
                PostRideQLockoutRemaining = Math.Max(0f, PostRideQLockoutRemaining - dt);
            if (ReverseCooldownRemaining > 0f)
                ReverseCooldownRemaining = Math.Max(0f, ReverseCooldownRemaining - dt);

            if (TrackActive)
            {
                // Keep track alive while Bruno is actively riding so it never vanishes out from under his hand!
                if (Phase != BrunoWPhase.Riding && Phase != BrunoWPhase.Grabbing)
                    TrackRemaining = Math.Max(0f, TrackRemaining - dt);
                if (TrackRemaining <= 0f
                    || (TrackRidesUsed >= MaxRides && Phase != BrunoWPhase.Riding && Phase != BrunoWPhase.Grabbing))
                {
                    ExpireTrack(sim, caster);
                }
            }

            if (Phase == BrunoWPhase.None) return;

            if (caster == null || !caster.IsAlive || caster.IsHiddenFromMap || Simulation.IsEffectivelyStunned(caster))
            {
                if (Phase == BrunoWPhase.Riding)
                    PostRideQLockoutRemaining = PostRideQLockoutDuration;
                if (IsOwnDash(caster))
                {
                    caster.Dash = null;
                    SettleIfOffNav(sim, caster);
                }
                ResetRidePhase();
                ExpireTrackIfExhausted(sim, caster);
                return;
            }

            if (Phase == BrunoWPhase.Approaching)
            {
                if (!TrackActive || !CanInitiateRide(caster)
                    || (BrunoD.Of(caster)?.Phase is BrunoZipperPhase dp && dp != BrunoZipperPhase.None))
                {
                    ResetRidePhase();
                    return;
                }
                var nearest = ClosestWalkablePointOnTrack(sim, caster.Position, out float casterT);
                if (Vector2.DistanceSquared(caster.Position, nearest) <= GrabRange * GrabRange
                    && CanGrabAcrossTerrain(sim, caster.Position, nearest))
                {
                    BeginGrabbing(sim, caster, nearest, PickRideForward(casterT));
                }
                else if (caster.MoveTarget == null)
                {
                    ResetRidePhase();
                }
                return;
            }

            if (Phase == BrunoWPhase.Grabbing)
            {
                PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
                if (PhaseRemaining <= 0f)
                    BeginRidingDash(sim, caster, emitRideStartCue: true, toggleOpenState: false);
                return;
            }

            if (Phase == BrunoWPhase.Riding)
            {
                UpdateSliderFromUnit(caster.Position);
                if (!IsOwnDash(caster))
                {
                    PostRideQLockoutRemaining = PostRideQLockoutDuration;
                    ResetRidePhase();
                    ExpireTrackIfExhausted(sim, caster);
                }
                return;
            }

            if (Phase == BrunoWPhase.Kicking)
            {
                if (!IsOwnDash(caster))
                    ResetRidePhase();
            }
        }

        void UpdateSliderFromUnit(Vector2 pos)
        {
            ClosestPointOnSegment(pos, TrackStart, TrackEnd, out float t);
            TrackSliderU = Math.Clamp(t, 0.04f, 0.96f);
        }

        void ResolveTrackSegment(Simulation sim, Unit caster, Vector2 aimPoint, out Vector2 startSpot, out Vector2 endSpot, out Vector2 dir)
        {
            var origin = caster.Position;
            dir = Simulation.SafeDirection(origin, aimPoint, caster.Facing, out _);
            startSpot = origin;
            if (sim != null && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(startSpot.X, startSpot.Y))
                startSpot = sim.SettleOnNav(startSpot);

            var rawEnd = startSpot + dir * EffectiveTrackLength(caster);
            if (sim != null && sim.Nav != null && sim.Nav.IsLoaded)
                endSpot = sim.Nav.TraceDashSegment(startSpot, rawEnd, out var wallStop) ? rawEnd : wallStop;
            else
                endSpot = rawEnd;
        }

        Vector2 ClosestWalkablePointOnTrack(Simulation sim, Vector2 pos, out float bestT)
        {
            var nearest = ClosestPointOnSegment(pos, TrackStart, TrackEnd, out bestT);
            if (sim == null || sim.Nav == null || !sim.Nav.IsLoaded) return nearest;
            if (sim.Nav.IsWalkablePoint(nearest.X, nearest.Y) && CanGrabAcrossTerrain(sim, pos, nearest))
                return nearest;

            const int samples = 16;
            bool foundReachable = false;
            float bestReachableSq = float.PositiveInfinity;
            Vector2 bestReachable = nearest;
            float bestReachableT = bestT;

            bool foundWalkable = false;
            float bestWalkableSq = float.PositiveInfinity;
            Vector2 bestWalkable = nearest;
            float bestWalkableT = bestT;

            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                var pt = Vector2.Lerp(TrackStart, TrackEnd, t);
                if (!sim.Nav.IsWalkablePoint(pt.X, pt.Y)) continue;
                float dSq = Vector2.DistanceSquared(pos, pt);
                if (dSq < bestWalkableSq)
                {
                    foundWalkable = true;
                    bestWalkableSq = dSq;
                    bestWalkable = pt;
                    bestWalkableT = t;
                }
                if (CanGrabAcrossTerrain(sim, pos, pt) && dSq < bestReachableSq)
                {
                    foundReachable = true;
                    bestReachableSq = dSq;
                    bestReachable = pt;
                    bestReachableT = t;
                }
            }

            if (foundReachable) { bestT = bestReachableT; return bestReachable; }
            if (foundWalkable) { bestT = bestWalkableT; return bestWalkable; }
            return nearest;
        }

        static void SettleIfOffNav(Simulation sim, Unit unit)
        {
            if (sim == null || unit == null || sim.Nav == null || !sim.Nav.IsLoaded) return;
            if (!sim.Nav.IsWalkablePoint(unit.Position.X, unit.Position.Y))
                unit.Position = sim.SettleOnNav(unit.Position);
        }

        static Vector2 ClosestPointOnSegment(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            var ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 1e-5f) { t = 0f; return a; }
            t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
            return a + ab * t;
        }

        void ExpireTrackIfExhausted(Simulation sim, Unit caster)
        {
            if (TrackActive && TrackRidesUsed >= MaxRides)
                ExpireTrack(sim, caster);
        }

        void ExpireTrack(Simulation sim, Unit caster)
        {
            if (!TrackActive) return;
            var expirePos = (TrackStart + TrackEnd) * 0.5f;
            TrackActive = false;
            TrackRemaining = 0f;
            TrackRidesUsed = 0;
            RecastRemaining = 0f;
            if (Phase == BrunoWPhase.Approaching)
                ResetRidePhase();
            EmitCue(sim, caster, CueTrackExpired, expirePos);
        }

        void ResetRidePhase()
        {
            Phase = BrunoWPhase.None;
            PhaseRemaining = 0f;
            ReversesUsed = 0;
            ReverseCooldownRemaining = 0f;
            KickHitApplied = false;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            if (IsOwnDash(caster))
            {
                caster.Dash = null;
                SettleIfOffNav(sim, caster);
            }
            ResetRidePhase();
            ExpireTrackIfExhausted(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            TrackActive = false;
            TrackRemaining = 0f;
            TrackRidesUsed = 0;
            RecastRemaining = 0f;
            PostRideQLockoutRemaining = 0f;
            CancelActive(sim, caster);
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            TrackActive = false;
            TrackRemaining = 0f;
            TrackRidesUsed = 0;
            RecastRemaining = 0f;
            RideCooldownRemaining = 0f;
            PostRideQLockoutRemaining = 0f;
            CancelActive(sim, caster);
        }

        internal override bool HasSnapshotState =>
            TrackActive || TrackId > 0 || TrackRidesUsed > 0 || Phase != BrunoWPhase.None
            || RecastRemaining > 0f || RideCooldownRemaining > 0f
            || PostRideQLockoutRemaining > 0f
            || ReverseCooldownRemaining > 0f || ReversesUsed > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(TrackActive);
            w.Write(TrackId);
            w.Write(TrackStart.X); w.Write(TrackStart.Y);
            w.Write(TrackEnd.X); w.Write(TrackEnd.Y);
            w.Write(TrackRemaining);
            w.Write(TrackRidesUsed);
            w.Write(TrackIsOpen);
            w.Write(TrackSliderU);
            w.Write((byte)Phase);
            w.Write(PhaseRemaining);
            w.Write(RideForward);
            w.Write(RideDirection.X); w.Write(RideDirection.Y);
            w.Write(PendingGrabPoint.X); w.Write(PendingGrabPoint.Y);
            w.Write(RecastRemaining);
            w.Write(RideCooldownRemaining);
            w.Write(ReverseCooldownRemaining);
            w.Write(ReversesUsed);
            w.Write(KickHitApplied);
            w.Write(PostRideQLockoutRemaining);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool active = r.ReadBoolean();
            int id = r.ReadInt32();
            float sx = r.ReadSingle(), sy = r.ReadSingle();
            float ex = r.ReadSingle(), ey = r.ReadSingle();
            float rem = r.ReadSingle();
            int ridesUsed = r.ReadInt32();
            bool isOpen = r.ReadBoolean();
            float sliderU = r.ReadSingle();
            byte phase = r.ReadByte();
            float phaseRem = r.ReadSingle();
            bool fwd = r.ReadBoolean();
            float dx = r.ReadSingle(), dy = r.ReadSingle();
            float gx = r.ReadSingle(), gy = r.ReadSingle();
            float recast = r.ReadSingle();
            float rideCd = r.ReadSingle();
            float revCd = r.ReadSingle();
            int revUsed = r.ReadInt32();
            bool kickHit = r.ReadBoolean();
            float postRideQLock = r.ReadSingle();

            if (phase > (byte)BrunoWPhase.Kicking
                || !float.IsFinite(sx) || !float.IsFinite(sy)
                || !float.IsFinite(ex) || !float.IsFinite(ey)
                || !(rem >= 0f) || float.IsInfinity(rem)
                || ridesUsed < 0 || ridesUsed > 16
                || !float.IsFinite(sliderU)
                || !(phaseRem >= 0f) || float.IsInfinity(phaseRem)
                || !float.IsFinite(dx) || !float.IsFinite(dy)
                || !float.IsFinite(gx) || !float.IsFinite(gy)
                || !(recast >= 0f) || float.IsInfinity(recast)
                || !(rideCd >= 0f) || float.IsInfinity(rideCd)
                || !(revCd >= 0f) || float.IsInfinity(revCd)
                || !(postRideQLock >= 0f && postRideQLock <= 10f)
                || revUsed < 0 || revUsed > 16)
                throw new InvalidDataException("Bad BrunoW state.");

            TrackActive = active;
            TrackId = id;
            TrackStart = new Vector2(sx, sy);
            TrackEnd = new Vector2(ex, ey);
            TrackRemaining = rem;
            TrackRidesUsed = ridesUsed;
            TrackIsOpen = isOpen;
            TrackSliderU = Math.Clamp(sliderU, 0f, 1f);
            Phase = (BrunoWPhase)phase;
            PhaseRemaining = phaseRem;
            RideForward = fwd;
            RideDirection = Simulation.SafeForwardOr(new Vector2(dx, dy), Vector2.UnitX);
            PendingGrabPoint = new Vector2(gx, gy);
            RecastRemaining = recast;
            RideCooldownRemaining = rideCd;
            ReverseCooldownRemaining = revCd;
            ReversesUsed = revUsed;
            KickHitApplied = kickHit;
            PostRideQLockoutRemaining = postRideQLock;
        }

        internal override void ResetSnapshotState()
        {
            ResetRidePhase();
            TrackActive = false;
            TrackId = 0;
            TrackStart = default;
            TrackEnd = default;
            TrackRemaining = 0f;
            TrackRidesUsed = 0;
            TrackIsOpen = false;
            TrackSliderU = 0f;
            RideForward = true;
            RideDirection = Vector2.UnitX;
            PendingGrabPoint = default;
            RecastRemaining = 0f;
            RideCooldownRemaining = 0f;
            PostRideQLockoutRemaining = 0f;
        }
    }
}
