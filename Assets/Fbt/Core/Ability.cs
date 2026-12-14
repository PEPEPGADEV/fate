using System;
using System.Numerics;

namespace Fbt.Core
{
    public enum DamageKind : byte { None, Magical, Pure, Adaptive }

    public enum ResourceBarStyle : byte { None, Charge, Overcharge, ComboFlight, Seals, Shin, ShinActive, Harmony, Destruction, FightingSpirit, Vengeance, Barrier }

    public readonly struct ResourceBarState
    {
        public readonly ResourceBarStyle Style;
        public readonly float Value;
        public readonly float Reserve;
        public readonly float Max;
        public readonly float Threshold1;
        public readonly float Threshold2;
        public readonly float Threshold3;
        public readonly float StepTick;

        public ResourceBarState(ResourceBarStyle style, float value, float reserve, float max,
            float t1 = 0f, float t2 = 0f, float t3 = 0f, float stepTick = 0f)
        {
            Style = style;
            Value = value;
            Reserve = reserve;
            Max = max;
            Threshold1 = t1;
            Threshold2 = t2;
            Threshold3 = t3;
            StepTick = stepTick;
        }
    }

    public readonly struct CastTarget
    {
        public readonly Vector2 Point;
        public readonly Unit Unit;
        public readonly float Angle;
        public readonly bool IsVector;

        internal CastTarget(Vector2 point, Unit unit, float angle = 0f, bool isVector = false)
        {
            Point = point;
            Unit = unit;
            Angle = angle;
            IsVector = isVector;
        }

        public static CastTarget None => default;
        public static CastTarget At(Vector2 point) => new CastTarget(point, null);
        public static CastTarget On(Unit unit) => new CastTarget(unit.Position, unit);
    }

    /// <summary>Role interface for abilities that support hold-to-vector bounce/ricochet/shatter casts.</summary>
    public interface IVectorBounceAbility
    {
        bool CanVectorCast(Unit caster);
        /// <summary>True when a plain (non-vector) cast passes through obstacles, so aiming through a wall stays straight unless the player explicitly drags a reflection off the wall.</summary>
        bool PassesThroughTerrain(Unit caster) => false;
        bool ComputeVectorRoute(Simulation sim, Unit caster, Vector2 aimPoint, float? bounceAngle,
            out Vector2 firstHit, out Vector2 hitNormal, out Vector2 secondEnd);
        /// <summary>When true, any ground/obstacle anchor engages vector aim (not just wall hits).</summary>
        bool AlwaysEngagesVector => false;
        /// <summary>When true, vector aim engages immediately on anchor press (returning false to skip vector hold when not on an anchor) and previews only the outgoing segment from <c>firstHit</c> to <c>secondEnd</c>.</summary>
        bool VectorPreviewStartsAtHit => false;
        /// <summary>Optional multi-ray spread fan originating from <c>firstHit</c> along the vector direction.</summary>
        bool TryGetVectorFanPreview(Unit caster, out int rayCount, out float spreadDegrees, out float rayLength)
        {
            rayCount = 0; spreadDegrees = 0f; rayLength = 0f; return false;
        }
    }

    // Numbers come from data; each ability's behavior is a subclass overriding Execute.
    /// <summary>Role interface for abilities that pull their owner off the ground battlefield (e.g. high-altitude sky flight) so they cannot capture or contest the round zone.</summary>
    public interface ICaptureZoneExcludedAbility
    {
        bool IsExcludedFromCaptureZone(Unit caster);
    }

    /// <summary>Role interface for 3D obstacle-anchoring grapple abilities (e.g. wire swing to roofs, walls, lamps, and trees).</summary>
    public interface IGrappleAnchorAbility
    {
        float GrappleMaxRange(Unit caster);
        bool CanGrappleNow(Simulation sim, Unit caster);
        bool IsGrappleActive(Unit caster);
        bool TryGetGrappleAnchor(Unit caster, out Vector2 anchorXY, out float anchorZ);
        bool ResolveFallbackAnchor(Simulation sim, Unit caster, Vector2 groundPoint, out Vector2 anchorXY, out float anchorZ);
        bool CanGrappleUnits(Unit caster) => false;
        bool ResolveUnitAnchor(Simulation sim, Unit caster, Vector2 groundPoint, int hoveredUnitId, out int targetUnitId, out Vector2 anchorXY, out float anchorZ)
        {
            targetUnitId = -1;
            anchorXY = default;
            anchorZ = 0f;
            return false;
        }
        /// <summary>Populates elevated priority 3D anchor points (X, Y in sim XY; Z in sim world height) such as hovering airborne daggers.</summary>
        int GetPriorityAirAnchors(Simulation sim, Unit caster, Span<Vector3> anchors) => 0;
        bool OnlyPriorityAirAnchors(Simulation sim, Unit caster) => false;
    }

    /// <summary>Role interface for point-target abilities that can 3D-snap clicks onto elevated air points (e.g. hovering airborne daggers).</summary>
    public interface IPriorityAirPointAbility
    {
        int GetPriorityAirPoints(Simulation sim, Unit caster, Span<Vector3> points);
        bool IsAirPointTargetEnabled(Unit caster) => true;
    }

    /// <summary>Role interface for abilities that can place/anchor on either walkable ground or vertical 3D map walls/obstacles.</summary>
    public interface ISurfaceAnchorAbility
    {
        float SurfaceMaxRange(Unit caster);
        bool WantsSurfacePreview(Unit caster) => true;
    }

    /// <summary>Describes an existing anchor whose link radius (or pending eviction marker) should be shown while aiming a new placement.</summary>
    public readonly struct PlacementLinkAnchor
    {
        public readonly Vector2 Center;
        public readonly float LinkRadius;
        public readonly float EvictMarkerRadius;
        public readonly bool WillEvict;

        public PlacementLinkAnchor(Vector2 center, float linkRadius, bool willEvict = false, float evictMarkerRadius = 0f)
        {
            Center = center;
            LinkRadius = linkRadius;
            WillEvict = willEvict;
            EvictMarkerRadius = evictMarkerRadius;
        }
    }

    /// <summary>Role interface for deployable/portal placement abilities that display link-range circles around existing anchors while aiming.</summary>
    public interface IPlacementLinkPreviewAbility
    {
        int GetPlacementLinkAnchors(Unit caster, Span<PlacementLinkAnchor> anchors);
    }

    /// <summary>Role interface for abilities that open an enemy-hero picker modal (e.g. Buy Phase target selection across Fog of War).</summary>
    public interface IEnemyHeroPickerAbility
    {
        bool UsesEnemyHeroPicker(Simulation sim, Unit caster);
        bool CanPickEnemyHero(Simulation sim, Unit caster, Unit target);
    }

    public abstract class Ability
    {
        /// <summary>Simulated seconds on the caster's clock; 0 = instant.</summary>
        public float CastTime { get; set; }
        public float Cooldown { get; set; }
        public float CooldownRemaining { get; internal set; }
        public bool IsReady => CooldownRemaining <= 0f;
        // Passive slots show cooldowns but never accept cast orders unless HasActiveForm swaps them to an active ability.
        public virtual bool IsPassive => false;
        public virtual bool IsPassiveFor(Unit caster) => IsPassive;
        internal virtual bool HasActiveForm => false;
        // Unit-target orders are validated before starting a cast; when UnitCastRange > 0, out-of-range orders chase into range.
        public virtual bool RequiresUnitTarget => false;
        public virtual bool RequiresUnitTargetFor(Unit caster) => RequiresUnitTarget;
        public virtual bool AllowsOptionalUnitTarget(Unit caster) => false;
        /// <summary>Maximum distance for optional unit targeting (0 = unlimited; defaults to RangeHintFor).</summary>
        public virtual float OptionalUnitTargetRangeFor(Unit caster) => RangeHintFor(caster);
        /// <summary>True when a unit-targeted ability can also be cast at a ground point (no unit target) for this caster.</summary>
        public virtual bool AllowsPointTarget(Unit caster) => false;
        /// <summary>True when cursor unit picking should prefer allied units over overlapping enemies (e.g. ally-protect casts).</summary>
        public virtual bool PrefersAllyTarget(Unit caster) => false;
        /// <summary>True when cursor unit picking may target the caster itself.</summary>
        public virtual bool AllowsSelfTarget(Unit caster) => false;
        public virtual float UnitCastRange => 0f;
        public virtual float UnitCastRangeFor(Unit caster) => UnitCastRange;
        protected internal virtual bool CanTarget(Simulation sim, Unit caster, CastTarget target) => !RequiresUnitTargetFor(caster) || target.Unit != null;
        public bool IsValidTarget(Simulation sim, Unit caster, CastTarget target) => CanTarget(sim, caster, target);
        /// <summary>Optional close-range forward distance used when pressing Alt + cast in first-person mode (0 = none).</summary>
        public virtual float CloseAlternateAimDistance(Unit caster) => 0f;
        /// <summary>True when first-person point aiming should snap onto a crosshair-locked active enemy Master (e.g. upgraded ambush).</summary>
        public virtual bool SnapsToLockedEnemyMaster(Unit caster) => false;
        /// <summary>The slot ability whose order casts this one (a recast, as Ikki E2 through E), or null.</summary>
        public Ability CastFrom { get; internal set; }

        /// <summary>
        /// Ticks after a cast start within which the next start of this ability cannot fall
        /// (cast plus cooldown at this time scale; the cast alone under <see cref="Simulation.Wtf"/>).
        /// A cast event moving by less is the same cast re-predicted on a shifted client timeline.
        /// </summary>
        public long MinRecastTicks(float timeScale, bool wtf = false) =>
            timeScale > 0f ? (long)((MinCastTime + (wtf ? 0f : Cooldown)) / timeScale / Simulation.TickDt) : long.MaxValue;

        /// <summary>Cooldown for this caster now (a talent, synergy, or modifier may scale it).</summary>
        public virtual float EffectiveCooldown(Unit caster) => caster != null ? Cooldown * caster.CooldownMultiplier : Cooldown;

        /// <summary>Cast time for this caster now (a buff may shorten it, as Ikki F does).</summary>
        public virtual float CastTimeFor(Unit caster) => CastTime;

        /// <summary>Cast time for this caster and specific cast target (e.g. unit-targeted vs point-targeted forms).</summary>
        public virtual float CastTimeFor(Unit caster, CastTarget target) => CastTimeFor(caster);

        /// <summary>Clip playback speed multiplier so shortened casts keep the same animation hit timing.</summary>
        public virtual float CastAnimationRateScale(Unit caster) => 1f;

        /// <summary>The shortest cast time <see cref="CastTimeFor"/> can return.</summary>
        protected virtual float MinCastTime => CastTime;

        /// <summary>The effect, after a cast completes. The cooldown is already running.</summary>
        protected internal abstract void Execute(Simulation sim, Unit caster, CastTarget target);

        /// <summary>The ability an order for this slot casts (Lua Spellbook swaps, as E to its recast while the marker flies).</summary>
        protected internal virtual Ability ActiveForm(Simulation sim, Unit caster) => this;
        protected internal virtual Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot) => null;
        protected internal virtual bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled) { handled = false; return false; }

        /// <summary>Intercepts non-cast unit orders (e.g. Move or Stop) while this ability owns an active state; return true when consumed.</summary>
        protected internal virtual bool TryInterceptOrder(Simulation sim, Unit caster, Order order) => false;

        /// <summary>Extra cast condition beyond cooldown and control (Lua CaptureCustomCastContext returning nil).</summary>
        protected internal virtual bool CanCast(Simulation sim, Unit caster) => true;

        /// <summary>False when a running cast loses its target or leash; cancels without spending cooldown.</summary>
        protected internal virtual bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target) => true;

        /// <summary>A dash started by this ability touched an enemy (once per enemy per dash).</summary>
        protected internal virtual void OnDashHit(Simulation sim, Unit caster, Unit target) { }

        /// <summary>A dash started by this ability ended (Lua DashManager on_finish).</summary>
        protected internal virtual void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) { }

        /// <summary>An attacking projectile launched by this ability touched a target (Lua on_hit).</summary>
        protected internal virtual void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target) { }

        /// <summary>A projectile launched by this ability was parried (Lua on_parry); return true to destroy it ("parried").</summary>
        protected internal virtual bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier) => false;

        /// <summary>A projectile launched by this ability ended (Lua on_finish).</summary>
        protected internal virtual void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason) { }

        /// <summary>A projectile launched by this ability lost a moving-attack clash (lower LVL than the opposing dash or projectile); return true to suppress the clash/pierce callout.</summary>
        protected internal virtual bool OnProjectileLostClash(Simulation sim, Unit source, Projectile losing, Projectile winningProjectile, Unit winningDasher, float contactT) => false;

        /// <summary>True when a lower-LVL projectile from this ability still collides with higher-LVL dashes that normally ignore lower clashes.</summary>
        protected internal virtual bool EngagesIgnoringHigherClash(Unit source) => false;

        /// <summary>Selects cast mode/state before cast time and cast-start reactions are evaluated.</summary>
        protected internal virtual void PrepareCast(Simulation sim, Unit caster, CastTarget target) { }

        /// <summary>The cast started (Lua OnCustomCastStarted), on both the server and the client mirror.</summary>
        protected internal virtual void OnCastStart(Simulation sim, Unit caster) { }

        /// <summary>True when cursor aim orders (<see cref="OrderKind.Aim"/>) can steer this ability during its cast windup.</summary>
        public virtual bool CanSteerCast => false;

        /// <summary>
        /// True when this ability charges during its cast windup and releases early when re-triggered
        /// (enabling optional hold-to-charge, release-to-launch input in View).
        /// </summary>
        public virtual bool SupportsHoldChargeRelease(Unit caster) => false;

        /// <summary>Updates aim/facing during a steerable cast windup.</summary>
        protected internal virtual bool OnCastAim(Simulation sim, Unit caster, Vector2 point) => false;

        /// <summary>True when an active post-cast stance accepts continuous <see cref="OrderKind.Aim"/> updates.</summary>
        public virtual bool CanSteerActive(Unit caster) => false;

        /// <summary>Updates aim/facing during an active steerable post-cast stance.</summary>
        protected internal virtual bool OnActiveAim(Simulation sim, Unit caster, Vector2 point) => false;

        /// <summary>Overrides the owner's vision profile (e.g. narrowed surrounding + extended forward cone during a charge).</summary>
        internal virtual bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
        {
            profile = default;
            return false;
        }

        /// <summary>A stun ended the cast before completion (Lua OnCustomCastAbort).</summary>
        protected internal virtual void OnCastInterrupted(Simulation sim, Unit caster) { }

        protected internal virtual void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
        {
            if (startCooldown) CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal virtual void ApplyCompleteCooldown(Simulation sim, Unit caster) =>
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);

        /// <summary>A defense this ability gave its caster parried an attack travelling along <paramref name="travel"/> (Lua on_parry).</summary>
        protected internal virtual void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel) { }

        /// <summary>A knockback started by this ability hit impassable terrain.</summary>
        protected internal virtual void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target) { }

        /// <summary>When true, knockbacks started by this ability collide mid-flight with other enemy units and intact map props.</summary>
        internal virtual bool CollidesKnockbackWithUnits => false;

        /// <summary>A knockback started by this ability slammed <paramref name="knocked"/> into <paramref name="hitUnit"/>.</summary>
        protected internal virtual void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) { }

        /// <summary>A knockback started by this ability slammed <paramref name="knocked"/> into an intact map prop.</summary>
        protected internal virtual void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) { }

        /// <summary>A projectile launched by this ability was batted/accelerated by <paramref name="batter"/>.</summary>
        protected internal virtual void OnProjectileBatted(Simulation sim, Unit source, Projectile projectile, Unit batter) { }

        /// <summary>Optional per-target hit filter for linear projectiles (e.g. 3D elevation check for first-person shots).</summary>
        internal virtual bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target) => true;

        /// <summary>
        /// A <see cref="ProjectileParams.StopOnTerrain"/> projectile hit solid terrain at <paramref name="hitPos"/>
        /// with outward normal <paramref name="hitNormal"/>. Return true if handled (e.g. ricochet) to keep it alive.
        /// </summary>
        protected internal virtual bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal) => false;

        /// <summary>Filters whether a <see cref="ProjectileParams.StopOnProps"/> projectile collides with a specific map prop.</summary>
        internal virtual bool ShouldStopProjectileOnProp(Simulation sim, Unit source, Projectile projectile, int propId, MapPropKind kind) =>
            kind != MapPropKind.Manhole;

        /// <summary>
        /// A <see cref="ProjectileParams.StopOnProps"/> projectile hit map prop <paramref name="propId"/> at <paramref name="hitPos"/>.
        /// Return true if handled to keep the projectile alive; default delegates to <see cref="OnProjectileTerrainHit"/>.
        /// </summary>
        protected internal virtual bool OnProjectilePropHit(Simulation sim, Unit source, Projectile projectile, int propId, Vector2 hitPos, Vector2 hitNormal) =>
            OnProjectileTerrainHit(sim, source, projectile, hitPos, hitNormal);

        /// <summary>Called after a projectile advances from <paramref name="fromPos"/> to <paramref name="toPos"/>, before distance/duration expiry.</summary>
        protected internal virtual void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos) { }

        /// <summary>Optional speed multiplier applied to a moving projectile each tick (e.g. frontal slow aura).</summary>
        internal virtual float ModifyProjectileSpeedScale(Simulation sim, Unit owner, Projectile projectile) => 1f;

        /// <summary>Reach (game units) within which this ability bats/kicks interactive street props (&gt; 0 enables proximity prop indicators).</summary>
        public virtual float InteractivePropReach(Unit caster) => 0f;

        /// <summary>True when this ability enables non-blocking procedural street clutter props on the map (without forcing melee bat highlight rings).</summary>
        public virtual bool EnablesProceduralMapClutter(Unit caster) => InteractivePropReach(caster) > 0f;

        /// <summary>A defense this ability gave its caster was pierced and broken by a higher-LVL attack.</summary>
        protected internal virtual void OnDefensePierced(Simulation sim, Unit caster) { }

        /// <summary>A defense this ability gave its caster was dispelled or ended externally.</summary>
        protected internal virtual void OnDefenseEnded(Simulation sim, Unit caster) { }

        /// <summary>A defense this ability gave its caster blocked or parried an attack (including zero-damage CC/utility hits).</summary>
        protected internal virtual void OnDefenseBlocked(Simulation sim, Unit caster, Unit attacker, bool parried) { }

        /// <summary>A defense this ability gave its caster blocked or reflected an attack/projectile with the given estimated damage.</summary>
        protected internal virtual void OnDefenseBlockedDamage(Simulation sim, Unit caster, float blockedDamage, bool parried) { }

        /// <summary>Attacker-aware overload of <see cref="OnDefenseBlockedDamage(Simulation, Unit, float, bool)"/>.</summary>
        protected internal virtual void OnDefenseBlockedDamage(Simulation sim, Unit caster, float blockedDamage, bool parried, Unit attacker) =>
            OnDefenseBlockedDamage(sim, caster, blockedDamage, parried);

        /// <summary>An attack or dash from this ability was blocked or parried by <paramref name="defender"/>'s defense.</summary>
        protected internal virtual void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried) { }

        /// <summary>Estimated damage a dash hit from this ability would deal to <paramref name="target"/> (used when blocked/parried by a shield).</summary>
        protected internal virtual float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target) => 0f;

        /// <summary>Estimated damage a projectile hit from this ability would deal to <paramref name="target"/> (used when blocked/reflected by a shield).</summary>
        protected internal virtual float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target) => 0f;

        /// <summary>True when this ability has non-default state that must travel in snapshots.</summary>
        internal virtual bool HasSnapshotState => false;
        internal virtual void WriteState(System.IO.BinaryWriter w) { }
        internal virtual void ReadState(System.IO.BinaryReader r, Simulation sim, Unit caster) { }
        internal virtual void ResetSnapshotState() { }
        internal virtual void ValidateSnapshotState(Unit caster) { }

        internal virtual bool BlocksOrder(Unit caster, Order order) => false;
        /// <summary>True for zero-interrupt toggle skills whose cast order must not cancel active channels or stances.</summary>
        public virtual bool IsInstantToggle => false;
        /// <summary>Called before an order executes on <paramref name="caster"/>; return true to consume the order.</summary>
        internal virtual bool OnOwnerOrder(Simulation sim, Unit caster, Order order) => false;
        internal virtual bool BlocksActions(Unit caster) => false;
        internal virtual bool BypassesOrderBuffer => false;
        internal virtual bool AllowsOrderBuffering(Unit caster) => true;
        internal virtual bool CancelsOnMoveOrOtherCast => false;
        internal virtual bool CancelsOnMoveOrOtherCastFor(Unit caster) => CancelsOnMoveOrOtherCast;
        internal virtual bool PreservesMoveOnCast => false;
        internal virtual bool PreservesMoveOnCastFor(Unit caster) => PreservesMoveOnCast;
        public virtual bool SuppressesDefaultCastClip(Unit caster) => false;
        internal virtual bool BreaksInvisibilityOnCast => true;
        internal virtual bool CanAbsorbElectrifiedPropShock(Unit owner) => false;
        internal virtual void OnElectrifiedPropShock(Simulation sim, Unit owner, int propId, Vector2 propPos) { }
        internal virtual void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other) { }
        internal virtual void OnOwnerOtherCastExecute(Simulation sim, Unit caster, Ability executed) { }
        internal virtual bool CancelsDashOnOrder(Unit caster) => false;
        internal virtual bool CancelsDashOnCast(Unit caster) => CancelsDashOnOrder(caster);
        internal virtual bool NotifiesReactionOnComplete => false;
        internal virtual bool SuppressStartReaction(Unit caster, float castTime) => false;
        internal virtual bool AllowsDashWhileComboAnchored => false;
        internal virtual bool IgnoresStunDuringCast(Unit caster) => false;
        internal virtual bool IgnoresStunDuringDash(Unit caster, DashState dash) => false;
        internal virtual bool IgnoresStunDuringActive(Unit caster) => false;
        internal virtual bool IgnoresMoveSpeedSlowsActive(Unit caster) => false;
        internal virtual bool IgnoresLowerLevelClash(Unit caster, DashState dash) => false;
        internal virtual bool DeflectsClashingAttacks(Unit caster, DashState dash) => false;
        internal virtual bool IsDirectDashHitFor(DashState dash, int targetId) => false;
        internal virtual bool BlocksTargetKnockback(Unit owner, Unit target) => false;
        internal virtual void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
        {
            if (strong) OnEnemyStrongDispelled(dispelledTarget);
        }
        internal virtual void OnEnemyStrongDispelled(Unit dispelledTarget) { }
        internal virtual bool TicksCooldownWhileDead => false;
        internal virtual bool TicksOrdinaryCooldown => true;
        internal virtual float CastRateMultiplier(Unit caster) => 1f;
        internal virtual bool AffectsUnitHeight => false;
        internal virtual int VisualSnapCount => 0;
        internal virtual bool IsDirectOnlyActive(Unit caster) => false;
        internal virtual bool IsHiddenFromMapActive(Unit caster) => false;
        /// <summary>True when this unit is a targetable companion that shares its owner hero's HP pool.</summary>
        internal virtual bool SharesOwnerHealth => false;
        internal virtual bool GrantsFreePathingActive(Unit caster) => false;
        internal virtual bool IsComboProtectedActive(Unit caster) => false;
        internal virtual bool PausesDefeatTimer(Unit caster) => IsComboProtectedActive(caster);
        internal virtual bool IsComboAnchoredActive(Unit caster) => false;
        internal virtual bool GrantsEnemyFogVisionActive(Unit caster) => false;
        internal virtual bool RevealsOwnerToEnemiesActive(Unit caster) => false;
        internal virtual bool RevealsTargetWithTrueSight(Unit owner, Unit target) => false;
        /// <summary>True when <paramref name="owner"/> grants True Sight across its current vision profile (respecting line of sight).</summary>
        internal virtual bool GrantsTrueSightInVision(Unit owner) => false;
        /// <summary>True when this ability may be cast during the pre-round Buy Phase.</summary>
        public virtual bool UsableInBuyPhase => false;
        /// <summary>Owner-aware variant of <see cref="UsableInBuyPhase"/> (e.g. talent-unlocked Buy Phase casts).</summary>
        public virtual bool UsableInBuyPhaseFor(Unit caster) => UsableInBuyPhase;
        /// <summary>True while this ability forces night lighting across the arena.</summary>
        public virtual bool ForcesNightSkyActive(Unit owner) => false;
        /// <summary>True while this ability electrifies conductive map props against opposing units.</summary>
        public virtual bool ElectrifiesConductivePropsActive(Unit owner) => false;
        /// <summary>True while this ability strips shared ally vision from opposing teams and caps their personal vision radius.</summary>
        public virtual bool IsolatesEnemyVisionActive(Unit owner, out float visionCap)
        {
            visionCap = -1f;
            return false;
        }
        internal virtual void StepAlways(Simulation sim, Unit caster) { }
        internal virtual void StepWhileDead(Simulation sim, Unit caster, float dt) { }
        internal virtual void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) { }
        internal virtual bool StepPostTurn(Simulation sim, Unit caster, float dt) => false;
        internal virtual void FollowAfterDashes(Simulation sim, Unit caster) { }
        internal virtual void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) { }
        internal virtual void OnOwnerStunnedBy(Simulation sim, Unit owner, Unit attacker, Modifier stun) { }
        internal virtual void OnOwnerCastInterruptedBy(Simulation sim, Unit owner, Unit attacker) { }
        internal virtual void CancelActive(Simulation sim, Unit caster) { }
        internal virtual void OnRoundReset(Simulation sim, Unit caster) => CancelActive(sim, caster);
        internal virtual void OnRoundStarted(Simulation sim, Unit caster) { }
        internal virtual void OnRoundEnded(Simulation sim, Unit caster, int winnerTeam) { }
        internal virtual void ResetRoundUsage() { }
        internal virtual float ResetRoundUsageCooldown() { ResetRoundUsage(); return 0f; }
        internal virtual void OnOwnerKilled(Simulation sim, Unit caster) { }
        internal virtual void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage) { }
        internal virtual bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount) => false;
        internal virtual bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = float.PositiveInfinity) => false;
        internal virtual bool TryPreventLethalDamage(Simulation sim, Unit owner, Unit source, float remainingDamage) => false;
        internal virtual bool BlocksSameTickCounterHit(Simulation sim, Unit owner) => false;
        internal virtual bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker) =>
            BlocksSameTickCounterHit(sim, owner);
        internal virtual void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage) { }
        internal virtual float UnitHeight(Simulation sim, Unit owner, Unit unit) => 0f;
        internal virtual void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source) { }
        internal virtual void ForceEndCombo(Simulation sim, Unit caster) { }

        public virtual int BaseCombatLevel => 0;
        public virtual bool HasCombatLevel => BaseCombatLevel > 0;
        public virtual int EffectiveCombatLevel(Unit caster) => BaseCombatLevel;
        public virtual DamageKind DamageKind => DamageKind.None;
        public virtual DamageKind DamageKindFor(Unit caster) => DamageKind;
        public virtual float RangeHint => 0f;
        public virtual float AreaHint => 0f;
        public virtual float AreaHintFor(Unit caster) => AreaHint;
        public virtual float OuterAreaHintFor(Unit caster) => 0f;
        public virtual float ConeAngleHintFor(Unit caster) => 0f;
        public virtual Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point) => point;
        public virtual float RangeHintFor(Unit caster) => RangeHint;
        /// <summary>Optional live ambient ground range ring shown for the local player while this passive/stance is ready (0 = hidden).</summary>
        public virtual float AmbientRangeHintFor(Unit caster) => 0f;
        public virtual float InnerRangeHintFor(Unit caster) => 0f;
        public virtual bool CenterRangeOnOwnerHero => false;
        /// <summary>Optional custom world-space origin for range indicators (e.g. an active Stand/companion); false uses default caster/owner origin.</summary>
        public virtual bool TryGetRangeOrigin(Simulation sim, Unit caster, out Vector2 origin)
        {
            origin = default;
            return false;
        }
        public virtual bool IsCombo => false;
        public virtual bool CanBypassCooldown(Unit caster) => false;
        public virtual bool IsToggleOn(Unit caster) => false;
        public virtual bool CanUseWhileStunned => false;
        public virtual bool IsExhausted(Simulation sim, Unit caster) => false;
        public virtual bool IsLocked(Simulation sim, Unit caster) => false;
        public virtual bool AimOnHudClick => RequiresUnitTarget;
        public virtual bool AimOnHudClickFor(Unit caster) => AimOnHudClick || RequiresUnitTargetFor(caster);
        public virtual bool CastCountsUp => false;
        public virtual bool CastCountsUpFor(Unit caster) => CastCountsUp;
        public virtual float CastFraction(Unit caster)
        {
            float t = CastTimeFor(caster);
            return t > 0f ? Math.Clamp(1f - caster.CastRemaining / t, 0f, 1f) : -1f;
        }
        public virtual float CastDisplayValue(Unit caster) => caster.CastRemaining;
        public virtual float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            return -1f;
        }
        public virtual (int current, int max) SlotCounter(Unit caster) => (0, 0);
        public virtual (float remaining, float total) ChargeCooldown => (0f, 0f);
        public virtual Ability AltSlotAbility(Simulation sim, Unit caster) => null;
        public virtual int QueuedOrderCount(Unit caster, int abilityIndex) => 0;
        public virtual bool HidesOtherSlots(Unit caster, int slotAbilityIndex) => false;
        internal virtual bool IsHiddenSlot(Unit caster) => false;
        public virtual bool HidesHud(Unit caster) => false;
        public virtual bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Simulation.CanActForCast(caster) && IsReady && CanCast(sim, caster);
        public virtual bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            state = default;
            return false;
        }
        public virtual bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state)
        {
            state = default;
            return false;
        }
        public virtual bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            return false;
        }
    }

    /// <summary>Role interface for charge-based abilities refreshed by round resets and Zelretch's Sword.</summary>
    public interface IChargeAbility
    {
        float RefillCharges(Unit caster);
    }

    /// <summary>Role interface for hero-unique resource abilities refilled to maximum by Black Market Beer.</summary>
    public interface IUniqueResourceRefillAbility
    {
        bool RefillUniqueResource(Simulation sim, Unit owner);
    }

    /// <summary>Role interface for passive/stored resources snapshotted and restored by Dante's Clock.</summary>
    public interface IRewindableResourceAbility
    {
        float CaptureClockResource();
        void RestoreClockResource(float saved);
    }

    internal interface ISameTickStunGuardAbility
    {
        bool BlocksSameTickStun(Simulation sim, Unit target, Modifier stun);
    }

    /// <summary>Role interface for abilities that support a right-click HUD toggle (e.g. cursor-aim mode).</summary>
    public interface IRightClickToggleAbility
    {
        bool CanRightClickToggle(Unit caster);
        bool ToggleRightClickMode(Simulation sim, Unit caster);
    }

    /// <summary>Role interface for abilities that spawn a clickable ground/surface zone the owner can interact with.</summary>
    public interface IGroundZoneInteractAbility
    {
        bool UsesAttackMoveInteract(Unit owner) => false;
        /// <summary>When true, input follows the user's ground-zone interaction setting (RMB by default, or Attack-Move when enabled).</summary>
        bool UsesUserInteractSetting(Unit owner) => false;
        bool TryGetInteractiveZone(Unit owner, out Vector2 center, out float radius, out float maxClickRange);
        bool MatchesInteractiveZone(Unit owner, Vector2 point)
        {
            return TryGetInteractiveZone(owner, out var center, out float radius, out float maxClickRange)
                && Vector2.DistanceSquared(point, center) <= radius * radius
                && (maxClickRange <= 0f || Vector2.DistanceSquared(owner.Position, point) <= maxClickRange * maxClickRange);
        }
        /// <summary>Squared 2D distance from <paramref name="point"/> to the nearest matched interactive target, or +infinity when unmatched (resolves overlapping ground zones).</summary>
        float InteractiveZoneDistanceSq(Unit owner, Vector2 point)
        {
            return MatchesInteractiveZone(owner, point) && TryGetInteractiveZone(owner, out var center, out _, out _)
                ? Vector2.DistanceSquared(point, center)
                : float.PositiveInfinity;
        }
        /// <summary>Optional 3D interactive hit spheres (X, Y in sim XY; Z = height above ground in sim u; W = radius) for elevated wall portals.</summary>
        int GetInteractiveZones(Unit owner, Span<Vector4> zones) => 0;
        bool TryInteractGroundZone(Simulation sim, Unit owner, Vector2 point);
    }

    public interface IAttackMoveBlinkAbility
    {
        bool HasAttackMoveBlinkReady(Simulation sim, Unit caster, out float range) { range = 0f; return false; }
        bool TryAttackMoveBlink(Simulation sim, Unit caster, Vector2 point);
    }

    /// <summary>Role interface for abilities that turn ground Attack-Move orders into a targeted ground throw/attack.</summary>
    public interface IAttackMoveGroundAbility
    {
        bool HasGroundAttackReady(Simulation sim, Unit caster);
        float GroundAttackRange(Unit caster);
        bool TryExecuteAttackMoveGround(Simulation sim, Unit caster, Vector2 point);
    }

    /// <summary>Role interface for abilities that intercept an attack-unit order to shadow/stalk a target instead of attacking.</summary>
    internal interface IAttackUnitShadowAbility
    {
        bool TryStartAttackUnitShadow(Simulation sim, Unit caster, Unit target);
        void CancelShadow(Unit caster);
    }

    internal interface IAttackClockCaptor { }

    /// <summary>Role interface for passive abilities that grant dynamic stat, magic-resistance, healing, incoming-damage, or stealth effects.</summary>
    public interface IPassiveStatsAbility
    {
        float AllStatsBonus(Unit owner) => 0f;
        float MaxHealthBonus(Unit owner) => 0f;
        float StrengthBonus(Unit owner) => 0f;
        float AgilityBonus(Unit owner) => 0f;
        float IntelligenceBonus(Unit owner) => 0f;
        float MoveSpeedBonus(Unit owner) => 0f;
        float MoveSpeedCap(Unit owner) => 0f;
        float VisionRadiusBonus(Unit owner) => 0f;
        float MagicResistanceBonus(Unit owner) => 0f;
        bool ForcesZeroMagicResistance(Unit owner) => false;
        float HealingEfficiencyPercent(Unit owner) => 0f;
        float IncomingDamageAmpPercent(Unit owner) => 0f;
        bool GrantsPersistentInvisibility(Unit owner) => false;
        bool GrantsCamouflage(Unit owner) => false;
        bool HidesHealthFromEnemies(Unit owner) => false;
    }

    /// <summary>Role interface for abilities that open an item-projection picker instead of casting blind.</summary>
    public interface IItemProjectionAbility
    {
        ItemId ActiveItem { get; }
        int FreeProjections { get; }
        int MaxFreeProjections { get; }
        bool IsUnlocked(Unit caster);
        int DiscountPercent(Unit caster);
        int EffectiveGoldCost(ItemId item);
        int CostInSeals(ItemId item, Unit caster = null);
        int GetProgress(ItemId item);
        int PlannedSeals(Simulation sim, Unit caster, ItemId item);
        float PlannedDuration(Simulation sim, Unit caster, ItemId item);
        bool IsProjectableItem(Unit hero, ItemId item);
        bool CanStartProjection(Simulation sim, Unit caster, ItemId item, out string rejectReason);
    }

    internal interface ITremorBurstListener
    {
        TremorFlavor ContributeTremorBurstFlavors(Unit owner);
        void OnTremorBurst(Simulation sim, Unit owner, Unit burster, Unit target, int stacks, ref TremorFlavor remainingFlavors, bool allowFriendly, bool forceScorch);
    }

    internal interface IProjectileReflector
    {
        bool TryReflectIncomingProjectile(Simulation sim, Unit owner, Projectile projectile, Vector2 contact, Vector2 targetPos);
    }

    /// <summary>Role interface for abilities that replace melee basic attacks with ranged projectile attacks.</summary>
    public interface IRangedBasicAttackAbility
    {
        bool IsRangedBasicAttackActive(Unit caster) => true;
        float BasicAttackRange(Unit caster);
        float BasicAttackInterval(Unit caster);
        float BasicAttackPoint(Unit caster);
        bool TryFireRangedBasicAttack(Simulation sim, Unit caster, Unit target);
    }

    /// <summary>Role interface for companion/stand controllers whose active companion performs basic attacks on behalf of its owner.</summary>
    internal interface IBasicAttackProxyAbility
    {
        bool IsBasicAttackProxyActive(Simulation sim, Unit owner);
        bool CanBasicAttackProxyAct(Simulation sim, Unit owner);
        Unit GetBasicAttackProxyUnit(Simulation sim, Unit owner);
        float BasicAttackProxyRange(Simulation sim, Unit owner);
        void PrepareBasicAttackProxy(Simulation sim, Unit owner, Unit target, float swingDuration);
        void KeepBasicAttackProxyAimed(Simulation sim, Unit owner, Unit target);
        void OnBasicAttackProxyLanded(Simulation sim, Unit owner, Unit target);
    }

    /// <summary>Role interface for revolver-cylinder ammo displays beside a unit's overhead health bar.</summary>
    public interface IAmmoDrumAbility
    {
        int Ammo { get; }
        int MaxAmmo { get; }
        bool IsArmed { get; }
        int SpentSeq { get; }
        int ReloadSeq { get; }
        int SpentStep { get; }
    }

    /// <summary>Role interface for abilities that react when an enemy starts casting a skill or using an item.</summary>
    internal interface IEnemyCastReactionAbility
    {
        void OnEnemyCastStarted(Simulation sim, Unit owner, Unit enemy, bool isItem);
    }

    /// <summary>Role interface for abilities that shift the local player into first-person free-aim shooting.</summary>
    public interface IFirstPersonAimAbility
    {
        bool IsFirstPersonActive(Unit caster);
        bool IsFirstPersonAimReady(Unit caster);
        bool CanFireFirstPersonShot(Unit caster);
        int FirstPersonShotsRemaining { get; }
        int FirstPersonMaxShots { get; }
        float FirstPersonAimRemaining { get; }
        float FirstPersonAimDuration { get; }
        float FirstPersonShotDelayRemaining { get; }
        float FirstPersonShotCooldown { get; }
        float FirstPersonBlend { get; }
        int FirstPersonFireSlot { get; }
        float EvaluateFirstPersonPowerScale(float distance) => 1f;
        float FirstPersonStunMinRange => 0f;
    }

    /// <summary>Role interface for persistent first-person mode abilities (camera, direct WASD movement, FPS keybinds, and aimed items without Noir filter).</summary>
    public interface IFirstPersonModeAbility
    {
        bool IsFirstPersonModeActive(Unit caster);
        bool UsesDirectFirstPersonMovement(Unit caster) => IsFirstPersonModeActive(caster);
        void RequestFirstPersonJump(Simulation sim, Unit caster) { }
        bool TryStepAirMove(MapNavGrid nav, Unit caster, float distance) => false;
        bool TrySwitchFirstPersonWeapon(Simulation sim, Unit caster, int mode) => false;
        bool IsSecondaryWeaponActive(Unit caster) => false;
        float SecondaryWeaponCooldownRemaining(Unit caster) => 0f;
    }

    /// <summary>Role interface for bounty-mark abilities (top-bar target selection, Wanted poster state, and fog sense pings).</summary>
    public interface IBountyHunterAbility
    {
        bool IsBountyActive(Unit owner);
        int BountyTargetUnitId { get; }
        bool BountyClaimed { get; }
        bool IsBountyPickOpen { get; }
        float BountyPickRemaining { get; }
        int BountyGoldReward { get; }
        bool CanPickBountyTarget(Simulation sim, Unit owner, Unit target);
        bool TryPickBountyTarget(Simulation sim, Unit owner, Unit target);
        bool TryGetBountyPing(out Vector2 position, out float remaining);
    }

    /// <summary>Role interface for abilities that react when any round hero is killed (receiving killer and assist participants).</summary>
    internal interface IHeroKillListener
    {
        void OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, System.Collections.Generic.IReadOnlyList<int> assisterIds);
    }

    /// <summary>Role interface for abilities that react when an allied hero takes damage from an enemy.</summary>
    internal interface IAllyDamageListener
    {
        void OnAllyHeroDamaged(Simulation sim, Unit owner, Unit allyVictim, Unit attacker, float damage);
    }

    /// <summary>Role interface for abilities that intercept or partially redirect incoming damage aimed at an allied hero before HP/barrier loss.</summary>
    internal interface IAllyDamageInterceptor
    {
        /// <summary>Return true when the hit is completely intercepted (ally takes 0); otherwise adjust <paramref name="amount"/> in place.</summary>
        bool InterceptAllyHeroDamage(Simulation sim, Unit owner, Unit allyVictim, Unit attacker, ref float amount, bool isDoT);
    }

    /// <summary>Role interface for abilities that observe every skill cast (including Master seals) and every active item use across all units.</summary>
    internal interface ICastAndItemObserver
    {
        void OnAnyAbilityCastStarted(Simulation sim, Unit owner, Unit caster, Ability ability);
        void OnAnyItemUsed(Simulation sim, Unit owner, Unit user, ItemId itemId);
    }

    /// <summary>Snapshot of a round-rule talent/ability exposed hero-agnostically to HUD panels.</summary>
    public readonly struct RoundRuleViewState
    {
        public readonly bool TalentUnlocked;
        public readonly bool CanPickNow;
        public readonly int OwnerUnitId;
        public readonly int OwnerTeam;
        public readonly int SelectedRule;
        public readonly int ActivationSeconds;
        public readonly float ActiveDuration;
        public readonly float RoundElapsed;
        public readonly bool IsActive;
        public readonly float ActiveRemaining;
        public readonly bool Violated;
        public readonly bool Expired;
        public readonly int ViolatorUnitId;
        public readonly int ViolatorTeam;
        public readonly bool ViolatorIsOwner;
        public readonly float BannerRemaining;
        public readonly bool InBuyPhase;
        public readonly float PickWindowRemaining;
        public readonly bool PickingForNextRound;
        public readonly int PendingNextRule;
        public readonly int PendingNextActivationSeconds;
        public readonly int MinActivationSeconds;

        public RoundRuleViewState(bool talentUnlocked, bool canPickNow, int ownerUnitId, int ownerTeam,
            int selectedRule, int activationSeconds, float activeDuration, float roundElapsed,
            bool isActive, float activeRemaining, bool violated, bool expired, int violatorUnitId, int violatorTeam,
            bool violatorIsOwner, float bannerRemaining, bool inBuyPhase, float pickWindowRemaining = -1f,
            bool pickingForNextRound = false, int pendingNextRule = 0, int pendingNextActivationSeconds = 0,
            int minActivationSeconds = 0)
        {
            TalentUnlocked = talentUnlocked;
            CanPickNow = canPickNow;
            OwnerUnitId = ownerUnitId;
            OwnerTeam = ownerTeam;
            SelectedRule = selectedRule;
            ActivationSeconds = activationSeconds;
            ActiveDuration = activeDuration;
            RoundElapsed = roundElapsed;
            IsActive = isActive;
            ActiveRemaining = activeRemaining;
            Violated = violated;
            Expired = expired;
            ViolatorUnitId = violatorUnitId;
            ViolatorTeam = violatorTeam;
            ViolatorIsOwner = violatorIsOwner;
            BannerRemaining = bannerRemaining;
            InBuyPhase = inBuyPhase;
            PickWindowRemaining = pickWindowRemaining;
            PickingForNextRound = pickingForNextRound;
            PendingNextRule = pendingNextRule;
            PendingNextActivationSeconds = pendingNextActivationSeconds;
            MinActivationSeconds = minActivationSeconds;
        }
    }

    /// <summary>Role interface for abilities that let their owner choose a timed per-round rule via reliable MatchAction.</summary>
    public interface IRoundRuleAbility
    {
        bool TryGetRoundRuleState(Simulation sim, Unit owner, out RoundRuleViewState state);
        bool TrySelectRoundRule(Simulation sim, Unit owner, int ruleId, int activationSeconds);
    }

    /// <summary>Role interface for abilities exposing a small segmented charge/cooldown micro-bar near the owner's overhead healthbar.</summary>
    public interface IOverheadChargeBarAbility
    {
        bool HasOverheadChargeBar(Unit owner);
        int OverheadChargeCount(Unit owner);
        int OverheadChargeMax(Unit owner);
        /// <summary>0..1 progress of the next recharging charge (1 when full).</summary>
        float OverheadChargeProgress(Unit owner);
        bool OverheadChargeOwnerOnly => true;
    }

    /// <summary>Role interface for abilities that allow casting non-teleport items while hidden, launching them from an alternate origin.</summary>
    public interface IHiddenItemCastOriginAbility
    {
        bool CanCastItemWhileHidden(Simulation sim, Unit caster, ItemId itemId);
        bool TryGetHiddenItemCastOrigin(Simulation sim, Unit caster, Vector2 targetPoint, out Vector2 origin, out Vector2 defaultForward);
        void OnHiddenItemCast(Simulation sim, Unit caster, ItemId itemId, Vector2 origin);
    }

    /// <summary>Role interface for abilities whose ground/wall zones may also be interacted with by allied heroes.</summary>
    public interface IAllyGroundZoneInteractAbility
    {
        bool UsesUserInteractSettingForAlly(Unit owner) => true;
        bool CanAllyInteract(Simulation sim, Unit owner, Unit ally);
        float AllyInteractiveZoneDistanceSq(Simulation sim, Unit owner, Unit ally, Vector2 point);
        int GetAllyInteractiveZones(Simulation sim, Unit owner, Unit ally, Span<Vector4> zones);
        bool TryAllyInteractGroundZone(Simulation sim, Unit owner, Unit ally, Vector2 point);
    }

    /// <summary>Role interface for abilities whose surface portals redirect allied projectiles mid-flight.</summary>
    internal interface IProjectilePortalRedirectAbility
    {
        bool TryRedirectAllyProjectile(Simulation sim, Unit owner, Projectile projectile, Vector2 fromPos, Vector2 toPos, out Vector2 exitPos);
    }
}
