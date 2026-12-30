using System;
using System.Numerics;

namespace Fbt.Core
{
    public enum DamageKind : byte { None, Magical, Pure, Adaptive }

    public enum ResourceBarStyle : byte { None, Charge, Overcharge, ComboFlight, Seals, Shin, ShinActive, Harmony, Destruction, FightingSpirit, Vengeance, Barrier, PortalCharges, Tohno, Nanaya, Ink, Eye, Bloodlust, TimedWindow }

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
        public readonly float CooldownRemaining;
        public readonly bool TickRunning;

        public ResourceBarState(ResourceBarStyle style, float value, float reserve, float max,
            float t1 = 0f, float t2 = 0f, float t3 = 0f, float stepTick = 0f, float cooldownRemaining = 0f, bool tickRunning = false)
        {
            Style = style;
            Value = value;
            Reserve = reserve;
            Max = max;
            Threshold1 = t1;
            Threshold2 = t2;
            Threshold3 = t3;
            StepTick = stepTick;
            CooldownRemaining = cooldownRemaining;
            TickRunning = tickRunning;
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

    // Numbers come from data; each ability's behavior is a subclass overriding Execute.
    // Narrow role interfaces (I*Ability / I*Listener) live in AbilityRoles.cs.
    /// <summary>Tactical delivery archetype reported by abilities for mimicry/counter classification (hero-agnostic).</summary>
    public enum AbilityMimicKind : byte
    {
        Auto = 0,
        DashSlash = 1,
        WindBlade = 2,
        ShadowAmbush = 3,
        CrossCleaver = 4,
        FlurryCounter = 5,
        DelayedCut = 6,
    }

    public abstract class Ability
    {
        /// <summary>Simulated seconds on the caster's clock; 0 = instant.</summary>
        public float CastTime { get; set; }
        public float Cooldown { get; set; }
        public float CooldownRemaining { get; internal set; }
        public bool IsReady => CooldownRemaining <= 0f;
        public virtual bool IsReadyFor(Unit caster) => IsReady;
        public virtual float CooldownRemainingFor(Unit caster) => CooldownRemaining;
        /// <summary>Context-aware readiness check (e.g. Round 8 Duel 1-use seals ignoring pre-duel CDs and respecting 1 s ally lockout).</summary>
        public virtual bool IsReadyFor(Simulation sim, Unit caster) => IsReadyFor(caster);
        /// <summary>Returns the cooldown values that HUD/tooltips should render for this caster in the current context.</summary>
        public virtual void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
        {
            remaining = CooldownRemainingFor(caster);
            total = EffectiveCooldown(caster);
        }
        // Latest cast of this ability, for its late hits (CurrentCast); not snapshot state, only the authority reads it.
        internal long LastCastTick = -1;
        internal int LastCastTargetId = -1;
        // Passive slots show cooldowns but never accept cast orders unless HasActiveForm swaps them to an active ability.
        public virtual bool IsPassive => false;
        public virtual bool IsPassiveFor(Unit caster) => IsPassive;
        internal virtual bool HasActiveForm => false;
        // Unit-target orders are validated before starting a cast; when UnitCastRange > 0, out-of-range orders chase into range.
        public virtual bool RequiresUnitTarget => false;
        public virtual bool RequiresUnitTargetFor(Unit caster) => RequiresUnitTarget;
        public virtual bool AllowsOptionalUnitTarget(Unit caster) => false;
        /// <summary>True when a unit-targeted ability can also be cast at a ground point (no unit target) for this caster.</summary>
        public virtual bool AllowsPointTarget(Unit caster) => false;
        /// <summary>True when cursor unit picking should prefer allied units over overlapping enemies (e.g. ally-protect casts).</summary>
        public virtual bool PrefersAllyTarget(Unit caster) => false;
        /// <summary>True when cursor unit picking may target the caster itself.</summary>
        public virtual bool AllowsSelfTarget(Unit caster) => false;
        /// <summary>True when self-cast (Alt+Key) preserves the live ground cursor point in <see cref="Order.Point"/> instead of replacing it with the caster's position.</summary>
        public virtual bool PreservesCursorPointOnSelfCast(Unit caster) => false;
        public virtual float UnitCastRange => 0f;
        public virtual float UnitCastRangeFor(Unit caster) => UnitCastRange;
        /// <summary>Per-target cast range override (0 = unlimited; defaults to <see cref="UnitCastRangeFor(Unit)"/>).</summary>
        public virtual float UnitCastRangeFor(Simulation sim, Unit caster, Unit target) => UnitCastRangeFor(caster);
        protected internal virtual bool CanTarget(Simulation sim, Unit caster, CastTarget target) => !RequiresUnitTargetFor(caster) || target.Unit != null;
        public bool IsValidTarget(Simulation sim, Unit caster, CastTarget target) => CanTarget(sim, caster, target);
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
        /// <summary>Optional target-dependent form routing (e.g. unit-targeted vs ground-targeted secondary ability with an independent cooldown).</summary>
        protected internal virtual Ability ResolveCastAbility(Simulation sim, Unit caster, CastTarget target) => this;
        public bool IsReadyForTarget(Simulation sim, Unit caster, CastTarget target) =>
            ResolveCastAbility(sim, caster, target).IsReadyFor(sim, caster);
        public float CooldownRemainingForTarget(Simulation sim, Unit caster, CastTarget target) =>
            ResolveCastAbility(sim, caster, target).CooldownRemainingFor(caster);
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

        /// <summary>Called after a dash started by this ability advances from <paramref name="fromPos"/> to <paramref name="toPos"/>, before arrival/duration expiry.</summary>
        protected internal virtual void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos) { }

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

        /// <summary>When true, a knockup (Height &gt; 0) hitting a wall clamps horizontal travel at the wall while finishing its vertical arc instead of aborting early.</summary>
        internal virtual bool PreservesAirArcOnWallHit => false;

        /// <summary>Maps linear knockback progress [0..1] to horizontal travel progress [0..1] (linear by default).</summary>
        internal virtual float EvaluateKnockbackHorizontalProgress(float linearProgress) => linearProgress;

        /// <summary>When true, knockbacks started by this ability collide mid-flight with other enemy units and intact map props.</summary>
        internal virtual bool CollidesKnockbackWithUnits => false;

        /// <summary>A knockback started by this ability slammed <paramref name="knocked"/> into <paramref name="hitUnit"/>.</summary>
        protected internal virtual void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit) { }

        /// <summary>A knockback started by this ability slammed <paramref name="knocked"/> into an intact map prop.</summary>
        protected internal virtual void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId) { }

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

        /// <summary>True when <paramref name="projectile"/> launched by this ability is concealed from opposing viewers at <paramref name="position"/>.</summary>
        public virtual bool IsProjectileHiddenFromEnemies(Simulation sim, Unit source, Projectile projectile, Vector2 position) => false;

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

        /// <summary>Attack-aware defense block/parry hook supplying the attacker's ability, its owning unit, delivery flags, and combat level.</summary>
        protected internal virtual void OnDefenseBlockedAttack(
            Simulation sim, Unit caster, Unit attacker, Unit attackerAbilityOwner,
            Ability attackerAbility, int attackerAbilityIndex, bool parried,
            bool isProjectile, bool isDash, int attackLevel) { }

        /// <summary>Optional explicit tactical archetype for skill-mimicry abilities; <see cref="AbilityMimicKind.Auto"/> infers from delivery and stats.</summary>
        internal virtual AbilityMimicKind MimicKind => AbilityMimicKind.Auto;

        /// <summary>When a companion/stand core executes an attack on behalf of its owner hero's ability, resolves that hero and ability.</summary>
        internal virtual bool TryResolveDelegatedAttackAbility(Simulation sim, Unit unit, out Unit ownerHero, out Ability heroAbility)
        {
            ownerHero = unit;
            heroAbility = this;
            return false;
        }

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
        /// <summary>True while a new cast of <paramref name="cast"/> must wait: a player's press is buffered, and the unit may move meanwhile.</summary>
        internal virtual bool DelaysCast(Unit caster, Ability cast) => false;
        internal virtual bool BypassesOrderBuffer => false;
        internal virtual bool AllowsOrderBuffering(Unit caster) => true;
        internal virtual bool CancelsOnMoveOrOtherCast => false;
        public virtual bool CancelsOnMoveOrOtherCastFor(Unit caster) => CancelsOnMoveOrOtherCast;
        internal virtual bool PreservesMoveOnCast => false;
        internal virtual bool PreservesMoveOnCastFor(Unit caster) => PreservesMoveOnCast || AllowsMovementDuringCastFor(caster);
        /// <summary>
        /// True when the caster may keep walking and interact with own ground zones during this ability's cast windup
        /// (e.g. a companion/Stand performs the cast independently of the owner's feet).
        /// </summary>
        internal virtual bool AllowsMovementDuringCast => false;
        internal virtual bool AllowsMovementDuringCastFor(Unit caster) => AllowsMovementDuringCast;
        public virtual bool SuppressesDefaultCastClip(Unit caster) => false;
        /// <summary>When true, enemy overhead unit bars hide the cast progress bar while this ability is casting.</summary>
        public virtual bool HidesCastBarFromEnemies => false;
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
        /// <summary>True when <see cref="UnitHeight"/> can return &gt; 0 for a unit other than its owner.</summary>
        internal virtual bool CanElevateOtherUnits => false;
        internal virtual int VisualSnapCount => 0;
        internal virtual bool IsDirectOnlyActive(Unit caster) => false;
        internal virtual bool IsHiddenFromMapActive(Unit caster) => false;
        /// <summary>True when this unit is a targetable companion that shares its owner hero's HP pool.</summary>
        internal virtual bool SharesOwnerHealth => false;
        /// <summary>True when dash/projectile hits pass through shared-health companions (e.g. Sticky Fingers) instead of consuming the hit on them.</summary>
        internal virtual bool IgnoresSharedCompanionHit(Simulation sim, Unit caster) => IsCombo;
        internal virtual float RefundBarrierCharge(Unit owner, float amount) => 0f;
        internal virtual bool GrantsFreePathingActive(Unit caster) => false;
        internal virtual bool IsComboProtectedActive(Unit caster) => false;
        internal virtual bool PausesDefeatTimer(Unit caster) => IsComboProtectedActive(caster);
        /// <summary>True while this ability prevents the round from ending (e.g. an active resurrection sequence).</summary>
        internal virtual bool BlocksRoundEnd(Unit caster) => false;
        /// <summary>True while a dead owner has a pending revive from this ability.</summary>
        internal virtual bool HasPendingRoundRevive(Unit caster) => false;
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
        /// <summary>True while this ability shuts off night streetlights and lit building windows across the arena.</summary>
        public virtual bool DisablesNightLightsActive(Unit owner) => false;
        /// <summary>True while this ability electrifies conductive map props against opposing units.</summary>
        public virtual bool ElectrifiesConductivePropsActive(Unit owner) => false;
        /// <summary>True while this ability strips shared ally vision from opposing teams and caps their personal vision radius.</summary>
        public virtual bool IsolatesEnemyVisionActive(Unit owner, out float visionCap)
        {
            visionCap = -1f;
            return false;
        }
        internal virtual void StepAlways(Simulation sim, Unit caster) { }
        internal virtual bool CanInterceptCast(Simulation sim, Unit caster) => false;
        internal virtual void StepWhileDead(Simulation sim, Unit caster, float dt) { }
        internal virtual void StepAbility(Simulation sim, Unit caster, float dt, float cdDt) { }
        internal virtual bool StepPostTurn(Simulation sim, Unit caster, float dt) => false;
        internal virtual void FollowAfterDashes(Simulation sim, Unit caster) { }
        internal virtual void OnOwnerStunned(Simulation sim, Unit caster, bool subTick) { }
        internal virtual void OnOwnerStunnedBy(Simulation sim, Unit owner, Unit attacker, Modifier stun) { }
        internal virtual void OnOwnerCastInterruptedBy(Simulation sim, Unit owner, Unit attacker) { }
        internal virtual void CancelActive(Simulation sim, Unit caster) { }
        /// <summary>Called when a round ends and units are returning to spawn/lobby: ends active effects without teleporting heroes back to mid-map origins or granting new-round refills.</summary>
        internal virtual void OnRoundReturn(Simulation sim, Unit caster) => CancelActive(sim, caster);
        internal virtual void ClearInSnowSlot(Simulation sim, Unit caster, int slot) { }
        internal virtual void OnRoundReset(Simulation sim, Unit caster) => CancelActive(sim, caster);
        internal virtual void OnRoundStarted(Simulation sim, Unit caster) { }
        internal virtual void OnRoundEnded(Simulation sim, Unit caster, int winnerTeam) { }
        internal virtual void ResetRoundUsage() { }
        internal virtual float ResetRoundUsageCooldown() { ResetRoundUsage(); return 0f; }
        /// <summary>Clears this ability's cooldown (and any synced partner cooldown) on an item/skill refresh, returning refunded seconds once.</summary>
        internal virtual float RefreshAbilityCooldown(Unit caster)
        {
            if (CooldownRemaining <= 0f) return 0f;
            float refunded = CooldownRemaining;
            CooldownRemaining = 0f;
            return refunded;
        }
        internal virtual void OnOwnerKilled(Simulation sim, Unit caster) { }
        internal virtual void OnPreventRevive(Simulation sim, Unit caster) { }
        internal virtual void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage) { }
        internal virtual bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount) => false;
        internal virtual bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = float.PositiveInfinity) => false;
        internal virtual bool TryPreventLethalDamage(Simulation sim, Unit owner, Unit source, float remainingDamage) => false;
        internal virtual bool TryPreventOwnerLethalDamage(Simulation sim, Unit carrier, Unit ownerHero, Unit source, float remainingDamage) => false;
        internal virtual bool BlocksSameTickCounterHit(Simulation sim, Unit owner) => false;
        internal virtual bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker) =>
            BlocksSameTickCounterHit(sim, owner);
        internal virtual void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage) { }
        internal virtual float UnitHeight(Simulation sim, Unit owner, Unit unit) => 0f;
        internal virtual void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source) { }
        internal virtual void ForceEndCombo(Simulation sim, Unit caster) { }

        public virtual int BaseCombatLevel => 0;
        public virtual bool HasCombatLevel => BaseCombatLevel > 0;
        public virtual bool HasCombatLevelFor(Unit caster) => HasCombatLevel;
        public virtual int EffectiveCombatLevel(Unit caster) => BaseCombatLevel;
        /// <summary>LVL of the hit this ability lands right now; override when one cast strikes with different LVLs.</summary>
        internal virtual int HitLevel(Unit caster) => EffectiveCombatLevel(caster);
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
        /// <summary>
        /// True when casting this ability with <paramref name="target"/> targets <paramref name="protectedUnit"/> directly
        /// or places <paramref name="protectedUnit"/> inside its expected AoE/cone hit region (used by harm-prevention rules).
        /// Pure linear dashes/projectiles return false so they can still be cast and pass harmlessly through the protected unit.
        /// </summary>
        internal virtual bool WouldThreatenProtectedUnit(Simulation sim, Unit caster, CastTarget target, Unit protectedUnit)
        {
            if (sim == null || caster == null || protectedUnit == null || !protectedUnit.IsAlive) return false;
            if (target.Unit != null && target.Unit.Id == protectedUnit.Id && sim.AreHostile(caster, target.Unit))
                return true;
            if (DamageKindFor(caster) == DamageKind.None && !HasCombatLevel)
                return false;

            float area = AreaHintFor(caster);
            float outerArea = OuterAreaHintFor(caster);
            float effectiveArea = Math.Max(area, outerArea);
            float coneAngle = ConeAngleHintFor(caster);
            float hull = Simulation.HullRadius;

            if (target.Unit != null && sim.AreHostile(caster, target.Unit) && effectiveArea > 0f)
            {
                float r = effectiveArea + hull;
                return Vector2.DistanceSquared(target.Unit.Position, protectedUnit.Position) <= r * r;
            }

            if (coneAngle > 0f)
            {
                float coneRadius = effectiveArea > 0f ? effectiveArea : RangeHintFor(caster);
                if (coneRadius <= 0f) return false;
                var origin = TryGetRangeOrigin(sim, caster, out var ro) ? ro : caster.Position;
                var toProtected = protectedUnit.Position - origin;
                float dist = toProtected.Length();
                if (dist > coneRadius + hull) return false;
                if (dist <= hull) return true;
                var aimDir = Simulation.SafeDirection(origin, target.Point, caster.Facing, out _);
                float halfRad = coneAngle * 0.5f * (MathF.PI / 180f);
                float hullPad = MathF.Asin(Math.Clamp(hull / dist, 0f, 1f));
                float dot = Math.Clamp(Vector2.Dot(aimDir, toProtected / dist), -1f, 1f);
                return MathF.Acos(dot) <= halfRad + hullPad;
            }

            if (effectiveArea > 0f)
            {
                Vector2 center;
                if (AimOnHudClickFor(caster))
                    center = ClampAreaCenter(sim, caster, target.Point);
                else
                    center = TryGetRangeOrigin(sim, caster, out var ro) ? ro : caster.Position;
                float r = effectiveArea + hull;
                return Vector2.DistanceSquared(center, protectedUnit.Position) <= r * r;
            }

            return false;
        }

        /// <summary>From how far the next basic attack may start while this ability empowers it, 0 = it does not. The owner sees it as a circle.</summary>
        public virtual float EmpoweredAttackRange => 0f;

        public virtual bool IsCombo => false;
        /// <summary>Context-aware combo check for abilities whose combo tier depends on the caster's active form.</summary>
        public virtual bool IsComboFor(Unit caster) => IsCombo;
        /// <summary>True when casting this ability enters a counter-attack or reactive ambush stance.</summary>
        public virtual bool IsCounterAbility(Unit caster) => false;
        /// <summary>True for dedicated defensive stances, parries, barriers, deflects, invulnerabilities, or counters.</summary>
        public virtual bool IsDefensiveAbility(Unit caster) => IsCounterAbility(caster);
        public virtual bool CanBypassCooldown(Unit caster) => false;
        /// <summary>True when a self-targeted cast (<c>Alt+Key</c>) may bypass the ability's primary cooldown (e.g. separate shield CD or instant recall).</summary>
        public virtual bool CanBypassCooldownForSelfCast(Unit caster) => CanBypassCooldown(caster);
        public virtual bool IsToggleOn(Unit caster) => false;
        /// <summary>True when an active toggle should also emit a generic "СТОЙКА" HUD buff chip (default false; most toggles highlight their ability slot or publish a dedicated modifier buff).</summary>
        public virtual bool ShowsToggleBuffInHud => false;
        public virtual bool CanUseWhileStunned => false;
        public virtual bool IsExhausted(Simulation sim, Unit caster) => false;
        public virtual bool IsLocked(Simulation sim, Unit caster) => false;
        /// <summary>False while a condition of the fight (not a relic, not a cooldown) still keeps the ability closed.</summary>
        public virtual bool IsOpen(Simulation sim, Unit caster) => true;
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

        /// <summary>Optional short label displayed in the HUD slot's counter badge (overrides <see cref="SlotCounter"/> when non-empty).</summary>
        public virtual string SlotBadgeText(Unit caster) => null;
        public virtual (float remaining, float total) ChargeCooldown => (0f, 0f);
        public virtual Ability AltSlotAbility(Simulation sim, Unit caster) => null;
        /// <summary>True when the HUD should show a dedicated mini-icon + independent cooldown badge for <see cref="AltSlotAbility"/>.</summary>
        public virtual bool ShowsDualCooldownSlot(Simulation sim, Unit caster) => false;
        public virtual int QueuedOrderCount(Unit caster, int abilityIndex) => 0;
        public virtual bool HidesOtherSlots(Unit caster, int slotAbilityIndex) => false;
        internal virtual bool IsHiddenSlot(Unit caster) => false;
        internal virtual bool IsHiddenSlot(Simulation sim, Unit caster) => IsHiddenSlot(caster);
        public virtual bool HidesHud(Unit caster) => false;
        public virtual bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            Simulation.CanActForCast(caster)
            && (sim == null || !sim.IsAbilityBlockedInDuel(caster, this))
            && IsReadyFor(sim, caster) && CanCast(sim, caster);
        public virtual bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            state = default;
            return false;
        }
        public virtual bool TryGetResourceBar(Unit caster, out ResourceBarState state, bool isOwnerViewer) =>
            TryGetResourceBar(caster, out state);
        public virtual bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state)
        {
            state = default;
            return false;
        }
        public virtual bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state, bool isOwnerViewer) =>
            TryGetSecondaryResourceBar(caster, out state);
        /// <summary>Optional compact overhead countdown pill shown above the unit's HP bar while a timed stance/perch window is active.</summary>
        public virtual bool TryGetOverheadTimer(Unit caster, out string label, out float remaining, out float duration, out bool ownerOnly)
        {
            label = null;
            remaining = 0f;
            duration = 0f;
            ownerOnly = false;
            return false;
        }
        public virtual bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            return false;
        }
        /// <summary>Emits a <see cref="SimEventKind.AbilityCue"/> for this ability if it is attached to <paramref name="caster"/>.</summary>
        protected void EmitCue(Simulation sim, Unit caster, int cue, Vector2? position = null)
        {
            if (sim == null || caster == null) return;
            int idx = caster.abilities.IndexOf(this);
            if (idx >= 0)
                sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, idx, position: position ?? caster.Position, secondaryId: cue);
        }

        public virtual string TargetMarkLabel => "МЕТКА";
        public virtual string TargetMarkStyleClass => null;
    }
}
