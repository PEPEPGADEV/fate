using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum BrunoZipperPhase : byte
    {
        None = 0,
        Approaching = 1,
        Entering = 2,
        Hidden = 3,
        Exiting = 4,
        UppercutWindup = 5,
        GrabWindup = 6,
        GrabPulling = 7,
        GrabTransit = 8,
        GrabBeatdown = 9,
    }

    public enum BrunoZipperExitKind : byte
    {
        Plain = 0,
        Uppercut = 1,
        Grab = 2,
    }

    public readonly struct BrunoZipperPortal
    {
        public readonly int Id;
        public readonly Vector2 Position;
        public readonly Vector2 SurfacePosition;
        public readonly Vector2 Normal;
        public readonly bool IsWall;
        public readonly float ClosingRemaining;
        public readonly float MineCooldownRemaining;

        public bool IsMineSnapped => ClosingRemaining > 0f;
        public bool IsMineOnCooldown => MineCooldownRemaining > 0f;

        public BrunoZipperPortal(
            int id,
            Vector2 position,
            Vector2 surfacePosition,
            Vector2 normal,
            bool isWall,
            float closingRemaining = 0f,
            float mineCooldownRemaining = 0f)
        {
            Id = id;
            Position = position;
            SurfacePosition = surfacePosition;
            Normal = normal;
            IsWall = isWall;
            ClosingRemaining = closingRemaining;
            MineCooldownRemaining = mineCooldownRemaining;
        }
    }

    /// <summary>
    /// Bruno Bucciarati F — Open Zipper:
    /// Sticky Fingers punches the ground (within 500 u) to unzip a portal (max 3 simultaneously;
    /// placing a 4th closes the oldest). Max link radius between any two portals is 2000 u.
    /// Interacting (RMB by default, or A-click via Settings) with a zipper walks Bruno to it and dives inside (spell_5).
    /// While hidden (up to 3 s), Bruno chooses an exit via Q (plain), W (Sticky Fingers uppercut), or E (Sticky Fingers grab &amp; pull to entry).
    /// </summary>
    public sealed partial class BrunoD : Ability, IGroundZoneInteractAbility, IGroundZoneRemoveAbility,
        IPlacementLinkPreviewAbility, ICaptureZoneExcludedAbility, IChargeAbility, IOverheadChargeBarAbility,
        IHiddenItemCastOriginAbility, IAllyGroundZoneInteractAbility, ISameTickStunGuardAbility
    {
        public const string Name = "bruno_d";
        public const int MaxPortalsCap = 6;

        public const int CueZipperOpened = 1;
        public const int CueZipperClosed = 2;
        public const int CueEnterStart = 3;
        public const int CueHiddenStart = 4;
        public const int CueExitStart = 5;
        public const int CueUppercutStart = 6;
        public const int CueUppercutHit = 7;
        public const int CueGrabReach = 8;
        public const int CueGrabLatch = 9;
        public const int CueGrabWhiff = 10;
        public const int CueGrabSubmerged = 11;
        public const int CueGrabEmerge = 12;

        public const float WallEntryStandOffset = 48f;
        const float WallMaxSettleDrift = 160f;
        const float WallClickHeightUnits = 115f;

        readonly BrunoZipperPortal[] portals = new BrunoZipperPortal[MaxPortalsCap];
        int portalCount;
        int nextPortalId = 1;

        public float CastRange { get; set; } = 500f;
        public int MaxZippers { get; set; } = 3;
        public float ChargeRestoreTime { get; set; } = 6.0f;
        public float LinkMaxRange { get; set; } = 2000f;
        public float MinPortalSpacing { get; set; } = 350f;
        public float ClickRadius { get; set; } = 135f;
        public float EnterRange { get; set; } = 115f;
        public float EnterDuration { get; set; } = 0.36f;
        public float MaxHideDuration { get; set; } = 3.0f;
        public float MinHideDuration { get; set; } = 0.20f;
        public float ExitDuration { get; set; } = 0.46f;
        public float ReenterCooldown { get; set; } = 7.0f;

        // W — Sticky Fingers Uppercut exit parameters.
        public int UppercutCombatLevel { get; set; } = 1;
        public float UppercutWindupDuration { get; set; } = 0.28f;
        public float UppercutExitDuration { get; set; } = 0.72f;
        public float UppercutRadius { get; set; } = 260f;
        public float UppercutMaxAimOffset { get; set; } = 180f;
        public float UppercutDamageMultiplier { get; set; } = 1.90f;
        public float UppercutKnockupHeight { get; set; } = 320f;
        public float UppercutKnockupDistance { get; set; } = 55f;
        public float UppercutKnockupDuration { get; set; } = 1.05f;
        public float UppercutStunDuration { get; set; } = 1.15f;

        // E — Sticky Fingers Grab & pull-to-entry exit parameters.
        public int GrabCombatLevel { get; set; } = 1;
        public float GrabWindupDuration { get; set; } = 0.24f;
        public float GrabRadius { get; set; } = 250f;
        public float GrabMaxAimOffset { get; set; } = 200f;
        public float GrabPullDuration { get; set; } = 0.36f;
        public float GrabTransitDuration { get; set; } = 0.22f;
        public float GrabEmergeDuration { get; set; } = 0.44f;
        public float GrabWhiffDuration { get; set; } = 0.52f;
        public float GrabDamageMultiplier { get; set; } = 1.60f;
        public float GrabPostStunDuration { get; set; } = 0.45f;

        public BrunoZipperExitQ ExitQ { get; internal set; }
        public BrunoZipperExitW ExitW { get; internal set; }
        public BrunoZipperExitE ExitE { get; internal set; }

        public int PortalCount => portalCount;
        public BrunoZipperPhase Phase { get; internal set; }
        public BrunoZipperExitKind ActiveExitKind { get; internal set; }
        public float PhaseRemaining { get; internal set; }
        public float PhaseTotalDuration { get; internal set; }
        public float HideElapsed { get; internal set; }
        public int ActiveZipperId { get; internal set; } = -1;
        public int SelectedExitZipperId { get; internal set; } = -1;
        public int EntryPortalId { get; internal set; } = -1;
        public Vector2 EntryPosition { get; internal set; }
        public Vector2 EntrySurfacePosition { get; internal set; }
        public Vector2 EntryNormal { get; internal set; } = Vector2.UnitX;
        public bool EntryIsWall { get; internal set; }
        public int GrabVictimId { get; internal set; } = -1;
        public Vector2 ExitStrikePoint { get; internal set; }
        public Vector2 ExitStrikeDir { get; internal set; } = Vector2.UnitX;
        public bool HasAimPoint { get; internal set; }
        public Vector2 AimPoint { get; internal set; }
        public float ReenterCooldownRemaining { get; internal set; }
        public int Charges { get; internal set; } = 3;
        public float ChargeRestoreRemaining { get; internal set; }
        float lastChargeRestoreTotal = 6.0f;

        public bool AllowStandWhileOwnerHidden =>
            Phase == BrunoZipperPhase.GrabWindup || Phase == BrunoZipperPhase.GrabPulling;

        public static BrunoD Of(Unit unit) => unit?.FindAbility<BrunoD>();
        public static bool IsHiddenInside(Unit unit) => Of(unit)?.Phase == BrunoZipperPhase.Hidden;

        public static BrunoD FromData()
        {
            var values = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            float F(string key, float def) => Kv1.Float(values, key, def);
            int maxZippers = Math.Clamp((int)F("max_zippers", 3f), 1, MaxPortalsCap);
            float chargeRestore = Math.Max(0.5f, F("charge_restore_time", 6.0f));
            return new BrunoD
            {
                CastTime = F("custom_cast_time", 0.26f),
                Cooldown = F("custom_cooldown", 0.25f),
                ChargeRestoreTime = chargeRestore,
                lastChargeRestoreTotal = chargeRestore,
                CastRange = F("cast_range", 500f),
                MaxZippers = maxZippers,
                Charges = maxZippers,
                cachedMaxZippers = maxZippers,
                LinkMaxRange = Math.Max(200f, F("link_max_range", 2000f)),
                MinPortalSpacing = Math.Max(0f, F("min_portal_spacing", 350f)),
                ClickRadius = F("click_radius", 135f),
                EnterRange = F("enter_range", 115f),
                EnterDuration = F("enter_duration", 0.36f),
                MaxHideDuration = F("hide_duration", 3.0f),
                MinHideDuration = F("min_hide_duration", 0.20f),
                ExitDuration = F("exit_duration", 0.46f),
                ReenterCooldown = F("reenter_cooldown", 7.0f),
                UppercutCombatLevel = Math.Max(0, (int)F("uppercut_combat_level", 1f)),
                UppercutWindupDuration = Math.Max(0.06f, F("uppercut_windup", 0.28f)),
                UppercutExitDuration = Math.Max(0.30f, F("uppercut_exit_duration", 0.72f)),
                UppercutRadius = Math.Max(80f, F("uppercut_radius", 260f)),
                UppercutMaxAimOffset = Math.Max(0f, F("uppercut_max_aim_offset", 180f)),
                UppercutDamageMultiplier = Math.Max(0f, F("uppercut_damage_multiplier", 1.90f)),
                UppercutKnockupHeight = Math.Max(40f, F("uppercut_knockup_height", 320f)),
                UppercutKnockupDistance = Math.Max(0f, F("uppercut_knockup_distance", 55f)),
                UppercutKnockupDuration = Math.Max(0.15f, F("uppercut_knockup_duration", 1.05f)),
                UppercutStunDuration = Math.Max(0f, F("uppercut_stun_duration", 1.15f)),
                GrabCombatLevel = Math.Max(0, (int)F("grab_combat_level", 1f)),
                GrabWindupDuration = Math.Max(0.06f, F("grab_windup", 0.24f)),
                GrabRadius = Math.Max(80f, F("grab_radius", 250f)),
                GrabMaxAimOffset = Math.Max(0f, F("grab_max_aim_offset", 200f)),
                GrabPullDuration = Math.Max(0.12f, F("grab_pull_duration", 0.36f)),
                GrabTransitDuration = Math.Max(0.06f, F("grab_transit_duration", 0.22f)),
                GrabEmergeDuration = Math.Max(0.20f, F("grab_emerge_duration", 0.44f)),
                GrabWhiffDuration = Math.Max(0.20f, F("grab_whiff_duration", 0.52f)),
                GrabDamageMultiplier = Math.Max(0f, F("grab_damage_multiplier", 1.60f)),
                GrabPostStunDuration = Math.Max(0f, F("grab_post_stun_duration", 0.45f)),
            };
        }

        public BrunoZipperPortal GetPortal(int index) => portals[index];

        public bool TryGetPortalById(int id, out BrunoZipperPortal portal)
        {
            for (int i = 0; i < portalCount; i++)
            {
                if (portals[i].Id == id)
                {
                    portal = portals[i];
                    return true;
                }
            }
            portal = default;
            return false;
        }

        /// <summary>True when at least one pair of active portals lies within effective link range.</summary>
        public bool ArePortalsLinked(Unit owner = null)
        {
            float maxR = ResolveLinkRange(owner);
            float maxSq = maxR * maxR;
            for (int i = 0; i < portalCount; i++)
            {
                if (portals[i].IsMineSnapped) continue;
                for (int j = i + 1; j < portalCount; j++)
                {
                    if (portals[j].IsMineSnapped) continue;
                    if (Vector2.DistanceSquared(portals[i].Position, portals[j].Position) <= maxSq)
                        return true;
                }
            }
            return false;
        }

        /// <summary>True when <paramref name="portalId"/> exists and has at least one other active portal within effective link range.</summary>
        public bool IsPortalLinked(int portalId, Unit owner = null)
        {
            if (portalCount < 2 || !TryGetPortalById(portalId, out var p) || p.IsMineSnapped) return false;
            float maxR = ResolveLinkRange(owner);
            float maxSq = maxR * maxR;
            for (int i = 0; i < portalCount; i++)
            {
                if (portals[i].Id == portalId || portals[i].IsMineSnapped) continue;
                if (Vector2.DistanceSquared(p.Position, portals[i].Position) <= maxSq)
                    return true;
            }
            return false;
        }

        /// <summary>First portal index that will remain open after placing one new zipper (earlier indices will be evicted).</summary>
        public int SurvivingStartIndexForNewPlacement(Unit owner = null)
        {
            int limit = ResolveMaxZippers(owner);
            return portalCount >= limit ? portalCount - limit + 1 : 0;
        }

        /// <summary>True when Bruno can exit at <paramref name="toPortalId"/> after entering <paramref name="fromPortalId"/>.</summary>
        public bool CanTravelBetween(int fromPortalId, int toPortalId, Unit owner = null)
        {
            if (fromPortalId == toPortalId) return true;
            if (!TryGetPortalById(fromPortalId, out var a) || !TryGetPortalById(toPortalId, out var b)) return false;
            if (a.IsMineSnapped || b.IsMineSnapped) return false;
            float maxR = ResolveLinkRange(owner);
            return Vector2.DistanceSquared(a.Position, b.Position) <= maxR * maxR;
        }

        /// <summary>True when placing a new zipper at <paramref name="candidatePos"/> would exceed effective link range from every surviving existing portal.</summary>
        public bool WouldExceedLinkRange(Vector2 candidatePos, Unit owner = null)
        {
            if (portalCount <= 0 || !Simulation.IsFinite(candidatePos)) return false;
            int start = SurvivingStartIndexForNewPlacement(owner);
            if (start >= portalCount) return false;
            float maxR = ResolveLinkRange(owner);
            float maxSq = maxR * maxR;
            bool anyLive = false;
            for (int i = start; i < portalCount; i++)
            {
                if (portals[i].IsMineSnapped) continue;
                anyLive = true;
                if (Vector2.DistanceSquared(portals[i].Position, candidatePos) <= maxSq)
                    return false;
            }
            return anyLive;
        }

        /// <summary>True when <paramref name="point"/> lies closer than <see cref="MinPortalSpacing"/> to any currently open portal.</summary>
        public bool IsTooCloseToExistingPortal(Vector2 point)
        {
            if (!(MinPortalSpacing > 0f) || portalCount <= 0 || !Simulation.IsFinite(point)) return false;
            float minSq = MinPortalSpacing * MinPortalSpacing;
            for (int i = 0; i < portalCount; i++)
            {
                if (Vector2.DistanceSquared(portals[i].Position, point) < minSq)
                    return true;
            }
            return false;
        }

        public Vector2 ResolvePlacementPoint(Simulation sim, Unit caster, CastTarget target, bool fromHidden)
        {
            if (caster == null) return target.Point;
            Vector2 origin = fromHidden
                ? ResolveHiddenPlacementOrigin(
                    caster,
                    Simulation.IsFinite(target.Point) ? target.Point : (HasAimPoint ? AimPoint : new Vector2(float.NaN, float.NaN)))
                : caster.Position;
            ResolvePlacement(sim, caster, target, origin, out var entryPos, out _, out _, out _);
            return entryPos;
        }

        public int GetPlacementLinkAnchors(Unit caster, Span<PlacementLinkAnchor> anchors)
        {
            if (caster == null || !caster.IsAlive
                || (Phase == BrunoZipperPhase.Hidden && !CanPlacePortalWhileHidden(caster))
                || portalCount <= 0)
                return 0;
            int written = 0;
            int surviveStart = SurvivingStartIndexForNewPlacement(caster);
            float linkR = EffectiveLinkMaxRange(caster);
            for (int i = 0; i < portalCount && written < anchors.Length; i++)
            {
                bool snapped = portals[i].IsMineSnapped;
                anchors[written++] = new PlacementLinkAnchor(
                    portals[i].Position,
                    snapped ? 0f : linkR,
                    willEvict: i < surviveStart,
                    evictMarkerRadius: ClickRadius,
                    minSpacingRadius: MinPortalSpacing);
            }
            return written;
        }

        public int EffectiveMaxCharges(Unit caster) => EffectiveMaxZippers(caster);

        public float EffectiveChargeRestoreTime(Unit caster) =>
            Math.Max(0.5f, ChargeRestoreTime * (caster?.CooldownMultiplier ?? 1f));

        public override float RangeHint => CastRange;
        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);
        public override bool TryGetRangeOrigin(Simulation sim, Unit caster, out Vector2 origin)
        {
            if (CanPlacePortalWhileHidden(caster))
            {
                origin = ResolveHiddenPlacementOrigin(caster, HasAimPoint ? AimPoint : new Vector2(float.NaN, float.NaN));
                return true;
            }
            origin = default;
            return false;
        }
        public override bool AimOnHudClick => true;
        public override bool AimOnHudClickFor(Unit caster) =>
            Phase != BrunoZipperPhase.Hidden || CanPlacePortalWhileHidden(caster);
        internal override bool AllowsMovementDuringCast => true;
        internal override bool PreservesAirArcOnWallHit => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => caster != null && caster.MoveTarget.HasValue;
        public override (int current, int max) SlotCounter(Unit caster) => (Charges, EffectiveMaxCharges(caster));
        public override (float remaining, float total) ChargeCooldown =>
            ChargeRestoreRemaining > 0f && lastChargeRestoreTotal > 0f
                ? (ChargeRestoreRemaining, lastChargeRestoreTotal)
                : (0f, 0f);

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float hideMax = EffectiveMaxHideDuration(caster);
            if (Phase == BrunoZipperPhase.Hidden && hideMax > 0f)
            {
                remainingSeconds = Math.Max(0f, PhaseRemaining);
                return Math.Clamp(remainingSeconds / hideMax, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public bool IsExcludedFromCaptureZone(Unit caster) => IsHiddenFromMapActive(caster);

        internal override bool IgnoresStunDuringActive(Unit caster) =>
            Phase == BrunoZipperPhase.Entering && BrunoTalents.HasOldOpezdalMemories(caster);

        bool ISameTickStunGuardAbility.BlocksSameTickStun(Simulation sim, Unit target, Modifier stun) =>
            Phase == BrunoZipperPhase.Entering && BrunoTalents.HasOldOpezdalMemories(target)
            && (sim == null || !sim.IsComboStun(stun?.Caster, stun))
            && stun != null && stun.CanDispel(strong: false, buffs: false, debuffs: true);

        internal override bool BlocksTargetKnockback(Unit owner, Unit target) =>
            (Phase == BrunoZipperPhase.Entering && owner != null && owner == target && BrunoTalents.HasOldOpezdalMemories(owner))
            || ((Phase == BrunoZipperPhase.GrabPulling || Phase == BrunoZipperPhase.GrabTransit || Phase == BrunoZipperPhase.GrabBeatdown)
                && target != null && target.Id == GrabVictimId);

        internal override bool IsHiddenFromMapActive(Unit caster) =>
            Phase == BrunoZipperPhase.Hidden
            || Phase == BrunoZipperPhase.GrabWindup
            || Phase == BrunoZipperPhase.GrabPulling
            || Phase == BrunoZipperPhase.GrabTransit
            || Phase == BrunoZipperPhase.GrabBeatdown;

        public override bool CanSteerActive(Unit caster) => Phase == BrunoZipperPhase.Hidden;

        internal override bool BlocksActions(Unit caster) =>
            Phase != BrunoZipperPhase.None && Phase != BrunoZipperPhase.Approaching;

        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
        {
            if (Phase == BrunoZipperPhase.Hidden)
            {
                if (slot is BrunoQ && ExitQ != null) return ExitQ;
                if (slot is BrunoW && ExitW != null) return ExitW;
                if (slot is BrunoE && ExitE != null) return ExitE;
            }
            return null;
        }

        internal override bool BlocksOrder(Unit caster, Order order)
        {
            if (order.Kind == OrderKind.Aim) return false;
            if (Phase == BrunoZipperPhase.Entering)
                return order.Kind != OrderKind.Stop;
            if (Phase == BrunoZipperPhase.Hidden)
            {
                if (order.Kind == OrderKind.Stop)
                    return !PendingHiddenPlacement;
                if (PendingHiddenPlacement)
                    return true;
                if (order.Kind == OrderKind.Cast && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count)
                {
                    var ab = caster.abilities[order.AbilityIndex];
                    if (ab is BrunoZipperExitAbility || ab is BrunoQ || ab is BrunoW || ab is BrunoE)
                        return false;
                    if (ab == this && IsReady && Charges > 0
                        && (BrunoTalents.HasOldOpezdalMemories(caster) || BrunoTalents.HasZipperMine(caster)))
                        return false;
                }
                return true;
            }
            if (Phase == BrunoZipperPhase.UppercutWindup || Phase == BrunoZipperPhase.GrabWindup
                || Phase == BrunoZipperPhase.GrabPulling || Phase == BrunoZipperPhase.GrabTransit
                || Phase == BrunoZipperPhase.GrabBeatdown)
                return true;
            return false;
        }

        public override bool CanUseInCurrentState(Simulation sim, Unit caster)
        {
            if (Phase == BrunoZipperPhase.Hidden)
            {
                var standCtrl = BrunoStandController.Of(caster);
                if (standCtrl != null && !standCtrl.CanUseStandSkill(sim, caster, this)) return false;
                return IsReady && Charges > 0 && !PendingHiddenPlacement
                    && (BrunoTalents.HasOldOpezdalMemories(caster)
                        || (BrunoTalents.HasZipperMine(caster)
                            && FindZipperMinePortalIndex(sim, caster, HasAimPoint ? AimPoint : default, anyPortalFallback: true) >= 0));
            }
            return base.CanUseInCurrentState(sim, caster);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (Charges <= 0) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && !standCtrl.CanUseStandSkill(sim, caster, this)) return false;
            if (Phase == BrunoZipperPhase.Hidden)
                return !PendingHiddenPlacement
                    && (BrunoTalents.HasOldOpezdalMemories(caster)
                        || (BrunoTalents.HasZipperMine(caster)
                            && FindZipperMinePortalIndex(sim, caster, HasAimPoint ? AimPoint : default, anyPortalFallback: true) >= 0));
            if (Phase != BrunoZipperPhase.None && Phase != BrunoZipperPhase.Approaching) return false;
            var q = BrunoQ.Of(caster);
            if (q != null && q.Phase != BrunoQPhase.None) return false;
            var w = BrunoW.Of(caster);
            if (w != null && w.Phase != BrunoWPhase.None && w.Phase != BrunoWPhase.Approaching) return false;
            if (BrunoE.Of(caster)?.IsDashing == true) return false;
            var r = BrunoR.Of(caster);
            if (r != null && r.Phase != BrunoRPhase.None) return false;
            var t = BrunoT.Of(caster);
            if (t != null && t.Phase != BrunoTPhase.None) return false;
            var arr = BrunoTArrivederci.Of(caster);
            if (arr != null && arr.Phase != BrunoArrivederciPhase.None) return false;
            if (BrunoStandBarrier.IsHolding(caster)) return false;
            if (BrunoCombo.Of(caster)?.IsControllingStand == true) return false;
            return true;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return false;
            bool hidden = Phase == BrunoZipperPhase.Hidden;
            if (IsZipperMineTarget(sim, caster, target, hidden))
                return true;
            if (hidden && !CanPlacePortalWhileHidden(caster))
                return false;
            return !IsTooCloseToExistingPortal(ResolvePlacementPoint(sim, caster, target, fromHidden: hidden));
        }

        protected internal override bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster == null || !caster.IsAlive) return false;
            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null && standCtrl.IsStandStunned(sim)) return false;
            return !IsTooCloseToExistingPortal(ResolvePlacementPoint(sim, caster, target, fromHidden: false));
        }

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster) =>
            SpendCastCharge(sim, caster);

        protected internal override void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown) SpendCastCharge(sim, caster);
        }

        void SpendCastCharge(Simulation sim, Unit caster)
        {
            int max = EffectiveMaxCharges(caster);
            float restoreTotal = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = restoreTotal;
            CooldownRemaining = sim != null && sim.Wtf ? 0f : EffectiveCooldown(caster);
            if (sim != null && sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            Charges = Math.Clamp(Charges, 0, max);
            if (Charges >= max) ChargeRestoreRemaining = restoreTotal;
            if (Charges > 0) Charges--;
            if (Charges < max && ChargeRestoreRemaining <= 0f)
                ChargeRestoreRemaining = restoreTotal;
        }

        void StepCastCharges(Simulation sim, Unit caster, float cdDt)
        {
            int max = EffectiveMaxCharges(caster);
            float total = EffectiveChargeRestoreTime(caster);
            lastChargeRestoreTotal = total;
            if (sim != null && sim.Wtf)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (Charges >= max)
            {
                Charges = max;
                ChargeRestoreRemaining = 0f;
                return;
            }
            if (ChargeRestoreRemaining <= 0f)
                ChargeRestoreRemaining = total;
            ChargeRestoreRemaining -= cdDt;
            while (Charges < max && ChargeRestoreRemaining <= 1e-4f)
            {
                Charges++;
                if (Charges < max) ChargeRestoreRemaining += total;
                else ChargeRestoreRemaining = 0f;
            }
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            ResolvePlacement(sim, caster, caster.CastTarget, caster.Position, out _, out var surfaceSpot, out var normal, out bool isWall);
            var dirToZipper = Simulation.SafeDirection(caster.Position, surfaceSpot, caster.Facing, out _);
            if (!caster.MoveTarget.HasValue && caster.Dash == null)
                Simulation.Face(caster, dirToZipper, instant: true);

            var standCtrl = BrunoStandController.Of(caster);
            if (standCtrl != null)
            {
                var strikeBack = isWall ? normal : -dirToZipper;
                var standPos = standCtrl.ClampToLeash(caster, surfaceSpot + strikeBack * 72f);
                var standFace = Simulation.SafeDirection(standPos, surfaceSpot, dirToZipper, out _);
                var action = isWall ? BrunoStandAction.PunchWall : BrunoStandAction.PunchGround;
                float hold = Math.Max(0.32f, CastTimeFor(caster) + 0.24f);
                standCtrl.SummonOrCommandStand(sim, caster, standPos, standFace, action, actionDuration: hold + 0.14f, holdDuration: hold);
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
            ExecutePlacement(sim, caster, target, fromHidden: false);

        void ExecutePlacement(Simulation sim, Unit caster, CastTarget target, bool fromHidden)
        {
            SyncCachedPortalLimits(caster);
            Vector2 origin = fromHidden
                ? ResolveHiddenPlacementOrigin(
                    caster,
                    Simulation.IsFinite(target.Point) ? target.Point : (HasAimPoint ? AimPoint : new Vector2(float.NaN, float.NaN)))
                : caster.Position;
            ResolvePlacement(sim, caster, target, origin, out var entryPos, out var surfacePos, out var normal, out bool isWall);
            if (IsTooCloseToExistingPortal(entryPos)) return;

            Vector2 oldAnchorPos = TryGetPortalById(ActiveZipperId, out var curActive) ? curActive.Position : EntryPosition;

            int limit = EffectiveMaxZippers(caster);
            while (portalCount >= limit)
                RemovePortalAt(sim, caster, 0);

            int id = nextPortalId++;
            if (nextPortalId > 30000) nextPortalId = 1;
            var portal = new BrunoZipperPortal(id, entryPos, surfacePos, normal, isWall);
            portals[portalCount++] = portal;
            EmitCue(sim, caster, fromHidden ? CueHiddenZipperOpened : CueZipperOpened, portal.SurfacePosition, portal.Id);

            if (fromHidden && Phase == BrunoZipperPhase.Hidden)
            {
                if (!TryGetPortalById(ActiveZipperId, out _))
                {
                    float linkR = EffectiveLinkMaxRange(caster);
                    float linkRSq = linkR * linkR;
                    BrunoZipperPortal migrated = portal;
                    if (SelectedExitZipperId > 0
                        && TryGetPortalById(SelectedExitZipperId, out var selPortal)
                        && !selPortal.IsMineSnapped
                        && Vector2.DistanceSquared(selPortal.Position, oldAnchorPos) <= linkRSq
                        && Vector2.DistanceSquared(selPortal.Position, portal.Position) <= linkRSq)
                    {
                        migrated = selPortal;
                    }
                    else if (portal.IsMineSnapped)
                    {
                        float bestDistSq = float.PositiveInfinity;
                        for (int i = 0; i < portalCount; i++)
                        {
                            var cand = portals[i];
                            if (cand.IsMineSnapped) continue;
                            float dSq = Vector2.DistanceSquared(cand.Position, oldAnchorPos);
                            if (dSq < bestDistSq)
                            {
                                bestDistSq = dSq;
                                migrated = cand;
                            }
                        }
                    }

                    ActiveZipperId = migrated.Id;
                    EntryPortalId = migrated.Id;
                    EntryPosition = migrated.Position;
                    EntrySurfacePosition = migrated.SurfacePosition;
                    EntryNormal = migrated.Normal;
                    EntryIsWall = migrated.IsWall;
                    caster.Position = migrated.Position;
                    caster.LastTeleportTick = sim.Tick;
                }
                UpdateAimSelection(HasAimPoint ? AimPoint : portal.Position, caster);
            }
        }

        void ResolvePlacement(
            Simulation sim,
            Unit caster,
            CastTarget target,
            Vector2 origin,
            out Vector2 entryPos,
            out Vector2 surfacePos,
            out Vector2 normal,
            out bool isWall)
        {
            var aimDir = Simulation.SafeDirection(origin, target.Point, caster.Facing, out double rawDist);
            float castRange = EffectiveCastRange(caster);
            float dist = (float)Math.Min(rawDist, castRange);
            var desired = dist > 1e-3f ? origin + aimDir * dist : origin + aimDir * 120f;

            if (sim != null && sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.IsWalkablePoint(desired.X, desired.Y))
                desired = sim.SettleOnNav(sim.ClampBlink(origin, desired));

            entryPos = desired;
            surfacePos = desired;
            normal = aimDir;
            isWall = false;
        }

        // ── IGroundZoneInteractAbility (RMB by default, or A-click via Settings) ──

        bool IGroundZoneInteractAbility.UsesAttackMoveInteract(Unit owner) => false;
        bool IGroundZoneInteractAbility.UsesUserInteractSetting(Unit owner) => true;

        bool IGroundZoneInteractAbility.TryGetInteractiveZone(Unit owner, out Vector2 center, out float radius, out float maxClickRange)
        {
            if (portalCount > 0 && CanInitiateZipperEnter(owner))
            {
                for (int i = portalCount - 1; i >= 0; i--)
                {
                    if (portals[i].IsMineSnapped) continue;
                    center = portals[i].Position;
                    radius = ClickRadius;
                    maxClickRange = 0f;
                    return true;
                }
            }
            center = default;
            radius = 0f;
            maxClickRange = 0f;
            return false;
        }

        bool IGroundZoneInteractAbility.MatchesInteractiveZone(Unit owner, Vector2 point) =>
            CanInitiateZipperEnter(owner) && FindClickedPortalIndex(point) >= 0;

        float IGroundZoneInteractAbility.InteractiveZoneDistanceSq(Unit owner, Vector2 point)
        {
            if (!CanInitiateZipperEnter(owner)) return float.PositiveInfinity;
            float hitR2 = ClickRadius * ClickRadius;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float d = Math.Min(Vector2.DistanceSquared(point, p.Position), Vector2.DistanceSquared(point, p.SurfacePosition));
                if (d <= hitR2 && d < bestDistSq)
                    bestDistSq = d;
            }
            return bestDistSq;
        }

        int IGroundZoneInteractAbility.GetInteractiveZones(Unit owner, Span<Vector4> zones)
        {
            if (!CanInitiateZipperEnter(owner) || portalCount <= 0) return 0;
            int written = 0;
            for (int i = 0; i < portalCount && written < zones.Length; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float zH = p.IsWall ? WallClickHeightUnits : 10f;
                zones[written++] = new Vector4(p.SurfacePosition.X, p.SurfacePosition.Y, zH, ClickRadius);
            }
            return written;
        }

        bool IGroundZoneInteractAbility.TryInteractGroundZone(Simulation sim, Unit owner, Vector2 point) =>
            TryCommandEnterZipper(sim, owner, point);

        // ── IGroundZoneRemoveAbility (dedicated keybind, any range, blocked inside portal) ──

        float RemoveClickRadius => ClickRadius + 20f;

        public bool CanRemovePortal(Unit owner) =>
            owner != null
            && owner.IsAlive
            && portalCount > 0
            && (Phase == BrunoZipperPhase.None || Phase == BrunoZipperPhase.Approaching)
            && !owner.IsHiddenFromMap
            && !owner.IsHiddenByItem
            && !Simulation.IsEffectivelyStunned(owner);

        bool IGroundZoneRemoveAbility.CanRemoveZone(Simulation sim, Unit owner) => CanRemovePortal(owner);

        string IGroundZoneRemoveAbility.RemoveZoneRejectReason(Simulation sim, Unit owner)
        {
            if (owner == null || !owner.IsAlive) return null;
            if (Phase != BrunoZipperPhase.None && Phase != BrunoZipperPhase.Approaching)
                return "НЕЛЬЗЯ ВНУТРИ ПОРТАЛА";
            if (Simulation.IsEffectivelyStunned(owner))
                return "ОГЛУШЁН";
            return null;
        }

        bool IGroundZoneRemoveAbility.MatchesRemovableZone(Unit owner, Vector2 point) =>
            CanRemovePortal(owner) && FindRemovablePortalIndex(point) >= 0;

        float IGroundZoneRemoveAbility.RemovableZoneDistanceSq(Unit owner, Vector2 point)
        {
            if (!CanRemovePortal(owner)) return float.PositiveInfinity;
            float hitR = RemoveClickRadius;
            float hitR2 = hitR * hitR;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float d = Math.Min(Vector2.DistanceSquared(point, p.Position), Vector2.DistanceSquared(point, p.SurfacePosition));
                if (d <= hitR2 && d < bestDistSq)
                    bestDistSq = d;
            }
            return bestDistSq;
        }

        int IGroundZoneRemoveAbility.GetRemovableZones(Unit owner, Span<Vector4> zones)
        {
            if (!CanRemovePortal(owner) || portalCount <= 0) return 0;
            int written = 0;
            float hitR = RemoveClickRadius;
            for (int i = 0; i < portalCount && written < zones.Length; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float zH = p.IsWall ? WallClickHeightUnits : 10f;
                zones[written++] = new Vector4(p.SurfacePosition.X, p.SurfacePosition.Y, zH, hitR);
            }
            return written;
        }

        bool IGroundZoneRemoveAbility.TryRemoveGroundZone(Simulation sim, Unit owner, Vector2 point)
        {
            if (sim == null || !CanRemovePortal(owner)) return false;
            int idx = FindRemovablePortalIndex(point);
            if (idx < 0) return false;
            RemovePortalAt(sim, owner, idx);
            return true;
        }

        int FindRemovablePortalIndex(Vector2 point)
        {
            if (!Simulation.IsFinite(point)) return -1;
            float hitR = RemoveClickRadius;
            float bestDistSq = hitR * hitR;
            int best = -1;
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float dPos = Vector2.DistanceSquared(point, p.Position);
                float dSurf = Vector2.DistanceSquared(point, p.SurfacePosition);
                float d = Math.Min(dPos, dSurf);
                if (d <= bestDistSq)
                {
                    bestDistSq = d;
                    best = i;
                }
            }
            return best;
        }

        public bool CanInitiateZipperEnter(Unit owner) =>
            owner != null && owner.IsAlive && portalCount > 0
            && (Phase == BrunoZipperPhase.None || Phase == BrunoZipperPhase.Approaching)
            && EnterCharges > 0
            && !Simulation.IsEffectivelyStunned(owner)
            && !BrunoStandBarrier.IsHolding(owner)
            && (BrunoW.Of(owner)?.Phase ?? BrunoWPhase.None) is BrunoWPhase.None or BrunoWPhase.Approaching
            && BrunoE.Of(owner)?.IsDashing != true
            && (BrunoT.Of(owner)?.Phase ?? BrunoTPhase.None) == BrunoTPhase.None
            && (BrunoTArrivederci.Of(owner)?.Phase ?? BrunoArrivederciPhase.None) == BrunoArrivederciPhase.None
            && BrunoCombo.Of(owner)?.IsControllingStand != true
            && !owner.IsAnchored && !owner.IsHiddenByItem && !owner.IsComboProtected;

        int FindClickedPortalIndex(Vector2 point)
        {
            float hitR2 = (ClickRadius + 8f) * (ClickRadius + 8f);
            int best = -1;
            float bestDistSq = hitR2;
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                float dPos = Vector2.DistanceSquared(point, p.Position);
                float dSurf = Vector2.DistanceSquared(point, p.SurfacePosition);
                float d = Math.Min(dPos, dSurf);
                if (d <= bestDistSq)
                {
                    bestDistSq = d;
                    best = i;
                }
            }
            return best;
        }

        bool TryCommandEnterZipper(Simulation sim, Unit owner, Vector2 point)
        {
            if (sim == null || !CanInitiateZipperEnter(owner)) return false;
            if (!Simulation.CanMoveOrInteract(owner)) return false;
            int idx = FindClickedPortalIndex(point);
            if (idx < 0) return false;
            var portal = portals[idx];

            var w = BrunoW.Of(owner);
            if (w != null && w.Phase == BrunoWPhase.Approaching)
                w.CancelActive(sim, owner);

            owner.AttackWardId = -1;
            owner.AttackSwingRemaining = 0f;
            owner.ClearPendingCast();
            owner.ClearPendingItem();

            float distSq = Math.Min(
                Vector2.DistanceSquared(owner.Position, portal.Position),
                Vector2.DistanceSquared(owner.Position, portal.SurfacePosition));
            if (distSq <= EnterRange * EnterRange)
            {
                BeginEntering(sim, owner, portal);
            }
            else
            {
                Phase = BrunoZipperPhase.Approaching;
                ActiveZipperId = portal.Id;
                PhaseRemaining = 0f;
                PhaseTotalDuration = 0f;
                sim.IssueMove(owner, portal.Position);
            }
            return true;
        }

        void BeginEntering(Simulation sim, Unit owner, BrunoZipperPortal portal)
        {
            owner.MoveTarget = null;
            owner.AttackWardId = -1;
            owner.AttackSwingRemaining = 0f;
            owner.ClearPendingCast();
            owner.ClearPendingItem();
            owner.ClearBufferedOrders();

            var faceDir = portal.IsWall
                ? -portal.Normal
                : Simulation.SafeDirection(owner.Position, portal.SurfacePosition, owner.Facing, out _);
            Simulation.Face(owner, faceDir, instant: true);

            Phase = BrunoZipperPhase.Entering;
            PhaseRemaining = EnterDuration;
            PhaseTotalDuration = EnterDuration;
            ActiveZipperId = portal.Id;
            SelectedExitZipperId = portal.Id;
            ActiveExitKind = BrunoZipperExitKind.Plain;
            HasAimPoint = false;
            HideElapsed = 0f;
            EmitCue(sim, owner, CueEnterStart, portal.SurfacePosition, portal.Id);
        }

        void BeginHidden(Simulation sim, Unit owner, BrunoZipperPortal portal)
        {
            owner.MoveTarget = null;
            owner.Knockback = null;
            owner.AttackWardId = -1;
            owner.AttackSwingRemaining = 0f;
            owner.ClearPendingCast();
            owner.ClearPendingItem();
            owner.ClearBufferedOrders();

            sim.DisplaceUnit(owner, this);
            owner.Position = portal.Position;
            owner.LastTeleportTick = sim.Tick;

            ConsumeEnterCharge(sim, owner);
            float hideMax = EffectiveMaxHideDuration(owner);
            Phase = BrunoZipperPhase.Hidden;
            PhaseRemaining = hideMax;
            PhaseTotalDuration = hideMax;
            HideElapsed = 0f;
            ActiveZipperId = portal.Id;
            SelectedExitZipperId = portal.Id;
            EntryPortalId = portal.Id;
            EntryPosition = portal.Position;
            EntrySurfacePosition = portal.SurfacePosition;
            EntryNormal = portal.Normal;
            EntryIsWall = portal.IsWall;
            GrabVictimId = -1;
            GrabBeatdownHitsDone = 0;
            ClearPendingHiddenPlacement();
            ActiveExitKind = BrunoZipperExitKind.Plain;
            HasAimPoint = false;

            BrunoStandController.Of(owner)?.NotifyOwnerHidInZipper(sim, owner);
            EmitCue(sim, owner, CueHiddenStart, portal.SurfacePosition, portal.Id);
        }

        void UpdateAimSelection(Vector2 point, Unit owner = null)
        {
            if (!Simulation.IsFinite(point)) return;
            AimPoint = point;
            HasAimPoint = true;
            if (portalCount == 0)
            {
                SelectedExitZipperId = -1;
                return;
            }
            if (portalCount == 1 || !IsPortalLinked(ActiveZipperId, owner))
            {
                SelectedExitZipperId = TryGetPortalById(ActiveZipperId, out _) ? ActiveZipperId : portals[portalCount - 1].Id;
                return;
            }

            int bestId = ActiveZipperId;
            float bestDistSq = float.PositiveInfinity;
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                if (p.IsMineSnapped) continue;
                if (!CanTravelBetween(ActiveZipperId, p.Id, owner)) continue;
                float d = Math.Min(
                    Vector2.DistanceSquared(point, p.Position),
                    Vector2.DistanceSquared(point, p.SurfacePosition));
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    bestId = p.Id;
                }
            }
            SelectedExitZipperId = bestId;
        }

        protected internal override bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
        {
            if (Phase != BrunoZipperPhase.Hidden) return false;
            UpdateAimSelection(point, caster);
            return true;
        }

        internal override bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
        {
            if (Phase == BrunoZipperPhase.Approaching)
            {
                if (order.Kind == OrderKind.AttackMove && order.TargetUnitId < 0 && FindClickedPortalIndex(order.Point) >= 0)
                    return false;
                if (order.Kind == OrderKind.Cast && order.AbilityIndex >= 0 && order.AbilityIndex < caster.abilities.Count
                    && sim != null && sim.ActiveForm(caster, order.AbilityIndex).AllowsMovementDuringCastFor(caster))
                    return false;
                if (order.Kind == OrderKind.Move || order.Kind == OrderKind.Stop
                    || order.Kind == OrderKind.Cast || order.Kind == OrderKind.AttackMove)
                {
                    ClearTransientPhase();
                }
            }
            return false;
        }

        protected internal override bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
        {
            if (Phase == BrunoZipperPhase.Entering)
            {
                if (order.Kind == OrderKind.Stop)
                {
                    ClearTransientPhase();
                    return true;
                }
                return false;
            }

            if (Phase == BrunoZipperPhase.Hidden)
            {
                if (PendingHiddenPlacement && order.Kind == OrderKind.Stop)
                {
                    ClearPendingHiddenPlacement();
                    return true;
                }
                return false;
            }

            if (order.Kind == OrderKind.AttackMove && order.TargetUnitId < 0
                && TryCommandEnterZipper(sim, caster, order.Point))
            {
                return true;
            }

            return false;
        }

        internal override void StepAlways(Simulation sim, Unit caster)
        {
            SyncCachedPortalLimits(caster);
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            SyncCachedPortalLimits(caster);
            StepCastCharges(sim, caster, Simulation.TickDt * caster.TimeScaleFor(TimeChannel.Cooldown));
            StepSnappedPortals(sim, caster, dt);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            SyncCachedPortalLimits(caster);
            StepCastCharges(sim, caster, cdDt);
            StepEnterChargeRecharge(sim, caster, cdDt);
            StepSnappedPortals(sim, caster, dt);

            switch (Phase)
            {
                case BrunoZipperPhase.Approaching:
                    if (!TryGetPortalById(ActiveZipperId, out var approachPortal) || approachPortal.IsMineSnapped || !CanInitiateZipperEnter(caster))
                    {
                        ClearTransientPhase();
                        break;
                    }
                    float distSq = Math.Min(
                        Vector2.DistanceSquared(caster.Position, approachPortal.Position),
                        Vector2.DistanceSquared(caster.Position, approachPortal.SurfacePosition));
                    if (distSq <= EnterRange * EnterRange && Simulation.CanMoveOrInteract(caster))
                    {
                        BeginEntering(sim, caster, approachPortal);
                    }
                    else if (!caster.MoveTarget.HasValue && Simulation.CanMoveOrInteract(caster))
                    {
                        ClearTransientPhase();
                    }
                    break;

                case BrunoZipperPhase.Entering:
                    bool uninterruptibleEnter = BrunoTalents.HasOldOpezdalMemories(caster);
                    bool enterBroken = !TryGetPortalById(ActiveZipperId, out var enterPortal) || enterPortal.IsMineSnapped
                        || (uninterruptibleEnter
                            ? (caster.IsComboProtected || caster.IsComboAnchored || Simulation.HasUndispellableStun(caster))
                            : (caster.Knockback != null || Simulation.IsEffectivelyStunned(caster)));
                    if (enterBroken)
                    {
                        ClearTransientPhase();
                        break;
                    }
                    // Smoothly center Bruno over the zipper before spell_5's downward plunge.
                    var toCenter = enterPortal.Position - caster.Position;
                    float remCenterTime = Math.Max(0.05f, PhaseRemaining - EnterDuration * 0.35f);
                    float moveFrac = Math.Clamp(dt / remCenterTime, 0f, 1f);
                    if (toCenter.LengthSquared() > 1f)
                        caster.Position += toCenter * moveFrac;
                    else
                        caster.Position = enterPortal.Position;

                    PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
                    if (PhaseRemaining <= 1e-4f)
                        BeginHidden(sim, caster, enterPortal);
                    break;

                case BrunoZipperPhase.Hidden:
                    HideElapsed += dt;
                    PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
                    if (BrunoTalents.HasOldOpezdalMemories(caster) && dt > 0f)
                        sim.Heal(caster, caster.MaxHealth * BrunoTalents.OldOpezdalHiddenHealPercentPerSec * dt);
                    if (PendingHiddenPlacement)
                    {
                        if (PhaseRemaining <= 1e-4f || portalCount == 0)
                        {
                            ClearPendingHiddenPlacement();
                        }
                        else
                        {
                            HiddenPlacementRemaining = Math.Max(0f, HiddenPlacementRemaining - dt);
                            if (HiddenPlacementRemaining <= 1e-4f)
                            {
                                var hiddenTarget = new CastTarget(
                                    HiddenPlacementTargetPoint,
                                    null,
                                    HiddenPlacementTargetAngle,
                                    HiddenPlacementTargetIsVector);
                                ClearPendingHiddenPlacement();
                                if (Charges > 0 && caster.IsAlive
                                    && !Simulation.IsEffectivelyStunned(caster)
                                    && !caster.IsSilenced
                                    && !IsTooCloseToExistingPortal(ResolvePlacementPoint(sim, caster, hiddenTarget, fromHidden: true)))
                                {
                                    SpendCastCharge(sim, caster);
                                    ExecutePlacement(sim, caster, hiddenTarget, fromHidden: true);
                                }
                            }
                        }
                    }
                    if (PhaseRemaining <= 1e-4f || portalCount == 0)
                        BeginExit(sim, caster, BrunoZipperExitKind.Plain, HasAimPoint ? AimPoint : default, HasAimPoint);
                    break;

                case BrunoZipperPhase.UppercutWindup:
                    StepUppercutWindup(sim, caster, dt);
                    break;

                case BrunoZipperPhase.GrabWindup:
                    StepGrabWindup(sim, caster, dt);
                    break;

                case BrunoZipperPhase.GrabPulling:
                    StepGrabPulling(sim, caster, dt);
                    break;

                case BrunoZipperPhase.GrabTransit:
                    StepGrabTransit(sim, caster, dt);
                    break;

                case BrunoZipperPhase.GrabBeatdown:
                    StepGrabBeatdown(sim, caster, dt);
                    break;

                case BrunoZipperPhase.Exiting:
                    if (caster.Knockback != null || Simulation.IsEffectivelyStunned(caster))
                    {
                        ClearTransientPhase();
                        break;
                    }
                    PhaseRemaining = Math.Max(0f, PhaseRemaining - dt);
                    if (PhaseRemaining <= 1e-4f)
                        ClearTransientPhase();
                    break;
            }
        }

        void ClearTransientPhase()
        {
            Phase = BrunoZipperPhase.None;
            ActiveExitKind = BrunoZipperExitKind.Plain;
            PhaseRemaining = 0f;
            PhaseTotalDuration = 0f;
            HideElapsed = 0f;
            ActiveZipperId = -1;
            SelectedExitZipperId = -1;
            EntryPortalId = -1;
            EntryPosition = default;
            EntrySurfacePosition = default;
            EntryNormal = Vector2.UnitX;
            EntryIsWall = false;
            GrabVictimId = -1;
            ExitStrikePoint = default;
            ExitStrikeDir = Vector2.UnitX;
            HasAimPoint = false;
            ClearPendingHiddenPlacement();
        }

        void EmitCue(Simulation sim, Unit caster, int cue, Vector2 pos, int portalId)
        {
            int idx = caster.abilities.IndexOf(this);
            int packed = (cue << 10) | (portalId & 0x3FF);
            sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: pos, secondaryId: packed);
        }

        public static void UnpackCue(int secondaryId, out int cue, out int portalId)
        {
            cue = (secondaryId >> 10) & 0x1F;
            portalId = secondaryId & 0x3FF;
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Phase == BrunoZipperPhase.Approaching)
                ClearTransientPhase();
            else if (Phase == BrunoZipperPhase.Entering && !BrunoTalents.HasOldOpezdalMemories(caster))
                ClearTransientPhase();
            else if (Phase == BrunoZipperPhase.Exiting || Phase == BrunoZipperPhase.UppercutWindup)
                ClearTransientPhase();
        }

        internal override void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
        {
            if (displaced == owner && source != this
                && (Phase == BrunoZipperPhase.Entering || Phase == BrunoZipperPhase.Exiting || Phase == BrunoZipperPhase.UppercutWindup))
            {
                if (Phase == BrunoZipperPhase.Entering && BrunoTalents.HasOldOpezdalMemories(owner) && (source == null || !source.IsCombo))
                    return;
                ClearTransientPhase();
            }
            else if (displaced != null && displaced.Id == GrabVictimId && source != this
                && (Phase == BrunoZipperPhase.GrabPulling || Phase == BrunoZipperPhase.GrabTransit || Phase == BrunoZipperPhase.GrabBeatdown))
            {
                AbortGrabAndEmerge(sim, owner);
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            EjectAlliesFromAllPortals(sim, caster);
            portalCount = 0;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            ReleaseGrabVictim(sim, caster, settleAtCurrent: true);
            ClearTransientPhase();
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            EjectAlliesFromAllPortals(sim, caster);
            portalCount = 0;
            nextPortalId = 1;
            Charges = EffectiveMaxCharges(caster);
            ChargeRestoreRemaining = 0f;
            lastChargeRestoreTotal = EffectiveChargeRestoreTime(caster);
            EnterCharges = MaxEnterCharges(caster);
            ReenterCooldownRemaining = 0f;
            GrabBeatdownHitsDone = 0;
        }

        internal override bool HasSnapshotState =>
            portalCount > 0 || Phase != BrunoZipperPhase.None || ReenterCooldownRemaining > 0f
            || nextPortalId != 1 || EnterCharges != 1 || PendingHiddenPlacement
            || Charges != MaxZippers || ChargeRestoreRemaining > 1e-4f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)portalCount);
            w.Write(nextPortalId);
            for (int i = 0; i < portalCount; i++)
            {
                var p = portals[i];
                w.Write(p.Id);
                w.Write(p.Position.X); w.Write(p.Position.Y);
                w.Write(p.SurfacePosition.X); w.Write(p.SurfacePosition.Y);
                w.Write(p.Normal.X); w.Write(p.Normal.Y);
                byte pFlags = (byte)((p.IsWall ? 1 : 0) | (p.ClosingRemaining > 0f ? 2 : 0) | (p.MineCooldownRemaining > 0f ? 4 : 0));
                w.Write(pFlags);
                if (p.ClosingRemaining > 0f) w.Write(p.ClosingRemaining);
                if (p.MineCooldownRemaining > 0f) w.Write(p.MineCooldownRemaining);
            }
            w.Write((byte)Phase);
            w.Write((byte)ActiveExitKind);
            w.Write(PhaseRemaining);
            w.Write(PhaseTotalDuration);
            w.Write(HideElapsed);
            w.Write(ActiveZipperId);
            w.Write(SelectedExitZipperId);
            w.Write(EntryPortalId);
            w.Write(GrabVictimId);
            byte flags = 0;
            if (HasAimPoint) flags |= 1 << 0;
            if (EntryIsWall) flags |= 1 << 1;
            if (Phase != BrunoZipperPhase.None) flags |= 1 << 2;
            w.Write(flags);
            if (HasAimPoint) { w.Write(AimPoint.X); w.Write(AimPoint.Y); }
            if (Phase != BrunoZipperPhase.None)
            {
                w.Write(EntryPosition.X); w.Write(EntryPosition.Y);
                w.Write(EntrySurfacePosition.X); w.Write(EntrySurfacePosition.Y);
                w.Write(EntryNormal.X); w.Write(EntryNormal.Y);
                w.Write(ExitStrikePoint.X); w.Write(ExitStrikePoint.Y);
                w.Write(ExitStrikeDir.X); w.Write(ExitStrikeDir.Y);
            }
            w.Write(ReenterCooldownRemaining);
            w.Write((byte)Math.Clamp(Charges, 0, MaxPortalsCap));
            w.Write(ChargeRestoreRemaining);
            WriteTalentSnapshot(w);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte count = r.ReadByte();
            int nextId = r.ReadInt32();
            if (count > MaxPortalsCap || nextId < 1 || nextId > 32000)
                throw new InvalidDataException("Bad BrunoD portal header.");

            portalCount = count;
            nextPortalId = nextId;
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                float px = r.ReadSingle(), py = r.ReadSingle();
                float sx = r.ReadSingle(), sy = r.ReadSingle();
                float nx = r.ReadSingle(), ny = r.ReadSingle();
                byte pFlags = r.ReadByte();
                if ((pFlags & ~0x07) != 0) throw new InvalidDataException("Bad BrunoD portal flags.");
                bool isWall = (pFlags & 1) != 0;
                float closingRem = (pFlags & 2) != 0 ? r.ReadSingle() : 0f;
                float mineCdRem = (pFlags & 4) != 0 ? r.ReadSingle() : 0f;
                if (id < 1 || !float.IsFinite(px) || !float.IsFinite(py)
                    || !float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(nx) || !float.IsFinite(ny)
                    || !(closingRem >= 0f && closingRem <= 15f)
                    || !(mineCdRem >= 0f && mineCdRem <= 60f))
                    throw new InvalidDataException("Bad BrunoD portal data.");
                portals[i] = new BrunoZipperPortal(
                    id, new Vector2(px, py), new Vector2(sx, sy),
                    Simulation.SafeForwardOr(new Vector2(nx, ny), Vector2.UnitX), isWall, closingRem, mineCdRem);
            }

            byte phaseByte = r.ReadByte();
            byte exitKindByte = r.ReadByte();
            float rem = r.ReadSingle();
            float totalDur = r.ReadSingle();
            float elapsed = r.ReadSingle();
            int activeId = r.ReadInt32();
            int exitId = r.ReadInt32();
            int entryId = r.ReadInt32();
            int grabVictim = r.ReadInt32();
            byte flags = r.ReadByte();
            if (phaseByte > (byte)BrunoZipperPhase.GrabBeatdown
                || exitKindByte > (byte)BrunoZipperExitKind.Grab
                || (flags & ~0x07) != 0
                || grabVictim < -1 || grabVictim >= sim.Units.Count
                || !(rem >= 0f) || float.IsInfinity(rem)
                || !(totalDur >= 0f) || float.IsInfinity(totalDur)
                || !(elapsed >= 0f) || float.IsInfinity(elapsed))
                throw new InvalidDataException("Bad BrunoD phase state.");

            Vector2 aim = default, entryPos = default, entrySurf = default, entryNorm = Vector2.UnitX;
            Vector2 strikePt = default, strikeDir = Vector2.UnitX;
            if ((flags & (1 << 0)) != 0)
            {
                float ax = r.ReadSingle(), ay = r.ReadSingle();
                if (!float.IsFinite(ax) || !float.IsFinite(ay)) throw new InvalidDataException("Bad BrunoD aim.");
                aim = new Vector2(ax, ay);
            }
            if ((flags & (1 << 2)) != 0)
            {
                float epx = r.ReadSingle(), epy = r.ReadSingle();
                float esx = r.ReadSingle(), esy = r.ReadSingle();
                float enx = r.ReadSingle(), eny = r.ReadSingle();
                float spx = r.ReadSingle(), spy = r.ReadSingle();
                float sdx = r.ReadSingle(), sdy = r.ReadSingle();
                if (!float.IsFinite(epx) || !float.IsFinite(epy)
                    || !float.IsFinite(esx) || !float.IsFinite(esy)
                    || !float.IsFinite(enx) || !float.IsFinite(eny)
                    || !float.IsFinite(spx) || !float.IsFinite(spy)
                    || !float.IsFinite(sdx) || !float.IsFinite(sdy))
                    throw new InvalidDataException("Bad BrunoD entry snapshot.");
                entryPos = new Vector2(epx, epy);
                entrySurf = new Vector2(esx, esy);
                entryNorm = Simulation.SafeForwardOr(new Vector2(enx, eny), Vector2.UnitX);
                strikePt = new Vector2(spx, spy);
                strikeDir = Simulation.SafeForwardOr(new Vector2(sdx, sdy), Vector2.UnitX);
            }
            float reenterCd = r.ReadSingle();
            if (!(reenterCd >= 0f) || float.IsInfinity(reenterCd))
                throw new InvalidDataException("Bad BrunoD reenter cooldown.");
            byte charges = r.ReadByte();
            float chargeRem = r.ReadSingle();
            if (charges > MaxPortalsCap || !(chargeRem >= 0f) || float.IsInfinity(chargeRem))
                throw new InvalidDataException("Bad BrunoD cast charges.");

            Phase = (BrunoZipperPhase)phaseByte;
            ActiveExitKind = (BrunoZipperExitKind)exitKindByte;
            PhaseRemaining = rem;
            PhaseTotalDuration = totalDur;
            HideElapsed = elapsed;
            ActiveZipperId = activeId;
            SelectedExitZipperId = exitId;
            EntryPortalId = entryId;
            GrabVictimId = grabVictim;
            ExitStrikePoint = strikePt;
            ExitStrikeDir = strikeDir;
            HasAimPoint = (flags & (1 << 0)) != 0;
            AimPoint = aim;
            EntryIsWall = (flags & (1 << 1)) != 0;
            EntryPosition = entryPos;
            EntrySurfacePosition = entrySurf;
            EntryNormal = entryNorm;
            ReenterCooldownRemaining = reenterCd;
            Charges = charges;
            ChargeRestoreRemaining = chargeRem;
            lastChargeRestoreTotal = EffectiveChargeRestoreTime(caster);
            ReadTalentSnapshot(r);
            SyncCachedPortalLimits(caster);
        }

        internal override void ResetSnapshotState()
        {
            ClearTransientPhase();
            portalCount = 0;
            nextPortalId = 1;
            Charges = MaxZippers;
            ChargeRestoreRemaining = 0f;
            lastChargeRestoreTotal = Math.Max(0.5f, ChargeRestoreTime);
            EnterCharges = 1;
            ReenterCooldownRemaining = 0f;
            GrabBeatdownHitsDone = 0;
        }
    }
}
