using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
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

    /// <summary>
    /// Role interface for unit-targeted abilities that also accept a vector direction and distance
    /// (lock a valid unit as the anchor, drag to aim direction and distance up to max range, release to cast).
    /// </summary>
    public interface IUnitVectorTargetAbility
    {
        bool CanUnitVectorCast(Simulation sim, Unit caster);
        /// <summary>Computes the throw/push route from <paramref name="anchorUnit"/> toward <paramref name="aimPoint"/> (or default direction when <paramref name="hasDrag"/> is false).</summary>
        bool ComputeUnitVectorRoute(Simulation sim, Unit caster, Unit anchorUnit, Vector2 aimPoint, bool hasDrag,
            out Vector2 startPoint, out Vector2 endPoint, out float impactRadius);
        /// <summary>Computes the locked route while winding up from <see cref="Unit.CastTarget"/>.</summary>
        bool ComputeLockedUnitVectorRoute(Simulation sim, Unit caster, CastTarget target,
            out Vector2 startPoint, out Vector2 endPoint, out float impactRadius);
    }

    /// <summary>Role interface for abilities that pull their owner off the ground battlefield (e.g. high-altitude sky flight) so they cannot capture or contest the round zone.</summary>
    public interface ICaptureZoneExcludedAbility
    {
        bool IsExcludedFromCaptureZone(Unit caster);
    }

    /// <summary>
    /// Role interface for abilities that lock combatants out of normal capture-zone play (e.g. body-possession / execution),
    /// suspending zone progress and holding overtime whenever an affected team has no other free live round heroes left to contest.
    /// </summary>
    internal interface ICaptureZoneIsolationAbility
    {
        bool TryGetCaptureZoneIsolatedUnits(Simulation sim, Unit owner, out Unit first, out Unit second);
    }

    /// <summary>Role interface for 3D obstacle-anchoring grapple abilities (e.g. wire swing to roofs, walls, lamps, and trees).</summary>
    public interface IGrappleAnchorAbility
    {
        float GrappleMaxRange(Unit caster);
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

    /// <summary>Describes an existing anchor whose link radius (or pending eviction / min-spacing marker) should be shown while aiming a new placement.</summary>
    public readonly struct PlacementLinkAnchor
    {
        public readonly Vector2 Center;
        public readonly float LinkRadius;
        public readonly float EvictMarkerRadius;
        public readonly bool WillEvict;
        public readonly float MinSpacingRadius;

        public PlacementLinkAnchor(Vector2 center, float linkRadius, bool willEvict = false, float evictMarkerRadius = 0f, float minSpacingRadius = 0f)
        {
            Center = center;
            LinkRadius = linkRadius;
            WillEvict = willEvict;
            EvictMarkerRadius = evictMarkerRadius;
            MinSpacingRadius = minSpacingRadius;
        }
    }

    /// <summary>Role interface for deployable/portal placement abilities that display link-range circles around existing anchors while aiming.</summary>
    public interface IPlacementLinkPreviewAbility
    {
        int GetPlacementLinkAnchors(Unit caster, Span<PlacementLinkAnchor> anchors);
    }

    /// <summary>Owner can inspect visible enemies' skill cooldowns, track their inventory through fog, and optionally read enemy gold.</summary>
    internal interface IEnemyInspectionPassive
    {
        bool RevealsEnemyGold(Unit owner) => false;
        bool SharesInspectionWithTeam(Unit owner) => false;
    }

    /// <summary>Role interface for charge-based abilities refreshed by round resets and Zelretch's Sword.</summary>
    public interface IChargeAbility
    {
        float RefillCharges(Unit caster);
    }

    /// <summary>Describes one sandbox/training state preset exposed by a hero ability in the Полигон drawer.</summary>
    public readonly struct SandboxPresetInfo
    {
        public readonly string Label;
        public readonly string Tooltip;
        public readonly bool IsActive;
        /// <summary>When true, rendered inside a compact dropdown selector + "Запустить" button rather than an individual button.</summary>
        public readonly bool IsChoice;
        /// <summary>Optional explicit preset index passed to <see cref="ISandboxPresetAbility.ApplySandboxPreset"/> (-1 = slot index).</summary>
        public readonly int PresetId;

        public SandboxPresetInfo(string label, string tooltip, bool isActive = false, bool isChoice = false, int presetId = -1)
        {
            Label = label;
            Tooltip = tooltip;
            IsActive = isActive;
            IsChoice = isChoice;
            PresetId = presetId;
        }
    }

    /// <summary>Role interface for hero abilities exposing training/sandbox presets (stacks, forms, evolutions) in the Полигон drawer.</summary>
    public interface ISandboxPresetAbility
    {
        string SandboxSectionTitle { get; }
        int GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets);
        int GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets, bool isSoloSandbox) => GetSandboxPresets(caster, presets);
        void ApplySandboxPreset(Simulation sim, Unit caster, int presetIndex);
        string SandboxExtraSectionTitle => null;
        int GetSandboxExtraPresets(Unit caster, Span<SandboxPresetInfo> presets) => 0;
        int GetSandboxExtraPresets(Unit caster, Span<SandboxPresetInfo> presets, bool isSoloSandbox) => GetSandboxExtraPresets(caster, presets);
        void ApplySandboxExtraPreset(Simulation sim, Unit caster, int presetIndex) { }
    }

    /// <summary>Role interface for hero-unique resource abilities partially or fully refilled by Black Market Beer.</summary>
    public interface IUniqueResourceRefillAbility
    {
        bool RefillUniqueResource(Simulation sim, Unit owner, float fraction);
    }

    /// <summary>Role interface for passive/stored resources snapshotted and restored by Dante's Clock.</summary>
    public interface IRewindableResourceAbility
    {
        float CaptureClockResource();
        void RestoreClockResource(float saved);
        float CaptureClockResource(Simulation sim, Unit owner) => CaptureClockResource();
        void RestoreClockResource(Simulation sim, Unit owner, float saved) => RestoreClockResource(saved);
    }

    internal interface ISameTickStunGuardAbility
    {
        bool BlocksSameTickStun(Simulation sim, Unit target, Modifier stun);
    }

    /// <summary>Role interface for abilities that highlight their HUD slot while an empowered or primed window is active (even before switching forms).</summary>
    public interface ISlotHighlightAbility
    {
        bool IsSlotHighlighted(Simulation sim, Unit caster);
    }

    internal interface INonComboKnockbackGuardAbility
    {
        bool BlocksNonComboKnockback(Simulation sim, Unit owner, Unit target);
    }

    /// <summary>Role interface for abilities that support a right-click HUD toggle (e.g. cursor-aim mode).</summary>
    public interface IRightClickToggleAbility
    {
        bool CanRightClickToggle(Unit caster);
        bool ToggleRightClickMode(Simulation sim, Unit caster);
    }

    /// <summary>Role interface for Masters with a branching route choice unlocked at an evolution milestone.</summary>
    public interface IMasterRouteAbility
    {
        bool IsRouteUnlocked(Unit caster);
        bool CanSelectRoute(Simulation sim, Unit caster);
        int SelectedRouteId { get; }
        bool TrySelectRoute(Simulation sim, Unit caster, int routeId);
    }

    /// <summary>
    /// Role interface for hero passives that keep an ALLIED Duelist's own Master fully open in the Round 8/16 Duel:
    /// that Master acts as a benched ally's replacement Master (Q/W/E/D seals usable once per duel, shared 1 s team lockout).
    /// </summary>
    public interface IDuelReplacementMasterAbility
    {
        bool OpensAllyDuelistMaster(Simulation sim, Unit owner);
    }

    /// <summary>Which user input toggle controls RMB vs Attack-Move interaction on a ground zone.</summary>
    public enum GroundZoneInteractPreference : byte
    {
        None = 0,
        /// <summary>Standard ground/wall portals and interactive zones (follows <c>GroundZoneInteractByAttackClick</c>).</summary>
        Portal = 1,
        /// <summary>Ground ride/glide tracks (follows <c>GroundTrackInteractByAttackClick</c>).</summary>
        Track = 2,
    }

    /// <summary>Role interface for abilities that spawn a clickable ground/surface zone the owner can interact with.</summary>
    public interface IGroundZoneInteractAbility
    {
        bool UsesAttackMoveInteract(Unit owner) => false;
        /// <summary>When true, input follows the user's ground-zone interaction setting (RMB by default, or Attack-Move when enabled).</summary>
        bool UsesUserInteractSetting(Unit owner) => false;
        /// <summary>Which user interaction toggle governs this zone when <see cref="UsesUserInteractSetting"/> is true.</summary>
        GroundZoneInteractPreference UserInteractPreference(Unit owner) =>
            UsesUserInteractSetting(owner) ? GroundZoneInteractPreference.Portal : GroundZoneInteractPreference.None;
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

    /// <summary>Role interface for abilities whose deployed ground/wall zones can be remotely removed at any range via <see cref="OrderKind.RemoveZone"/>.</summary>
    public interface IGroundZoneRemoveAbility
    {
        bool CanRemoveZone(Simulation sim, Unit owner);
        string RemoveZoneRejectReason(Simulation sim, Unit owner) => null;
        bool MatchesRemovableZone(Unit owner, Vector2 point);
        float RemovableZoneDistanceSq(Unit owner, Vector2 point);
        /// <summary>Optional 3D removable hit spheres (X, Y in sim XY; Z = height above ground in sim u; W = radius).</summary>
        int GetRemovableZones(Unit owner, Span<Vector4> zones) => 0;
        bool TryRemoveGroundZone(Simulation sim, Unit owner, Vector2 point);
    }

    /// <summary>Role interface for a hidden hero ability triggered by a dedicated special-action keybind (e.g. Z).</summary>
    public interface ISpecialActionAbility
    {
        bool HasSpecialAction(Unit owner);
        bool CanTriggerSpecialAction(Simulation sim, Unit owner);
        string SpecialActionRejectReason(Simulation sim, Unit owner) => null;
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

    /// <summary>Role interface for abilities that intercept an attack-unit order to shadow/stalk or lightning-strike a target instead of basic attacking.</summary>
    public interface IAttackUnitShadowAbility
    {
        bool RequiresExplicitAttackCommand => false;
        bool HasAttackUnitRange(Simulation sim, Unit caster, out float range) { range = 0f; return false; }
        bool TryStartAttackUnitShadow(Simulation sim, Unit caster, Unit target);
        void CancelShadow(Unit caster);
    }

    /// <summary>Role interface for abilities that defer/store outgoing hero-ability damage on enemy heroes instead of subtracting HP immediately.</summary>
    internal interface IOutgoingDamageDeferrer
    {
        bool CanDeferOutgoingDamage(Unit source, Unit targetHero, int abilityCode, DamageSourceKind sourceKind);
        bool TryDeferOutgoingDamage(Simulation sim, Unit source, Unit targetHero, float amount, int abilityCode, DamageSourceKind sourceKind);
    }

    internal interface IAttackClockCaptor { }

    /// <summary>
    /// Role interface for skills that judge the moment of a press by the frame its player saw (<see cref="Unit.PressLag"/>):
    /// a press made before its window appeared on screen, or after the visual window already closed during server grace, is dropped.
    /// </summary>
    internal interface IPressTiming
    {
        bool IsPressOutsideWindow(Simulation sim, Unit owner, Ability pressed);
    }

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
        float VisionRadiusBonus(Simulation sim, Unit owner) => VisionRadiusBonus(owner);
        float MagicResistanceBonus(Unit owner) => 0f;
        bool ForcesZeroMagicResistance(Unit owner) => false;
        float HealingEfficiencyPercent(Unit owner) => 0f;
        /// <summary>Percentage cooldown reduction applied when this unit starts an item cooldown (e.g. 25 = -25% CD).</summary>
        float ItemCooldownPercent(Unit owner) => 0f;
        float IncomingDamageAmpPercent(Unit owner) => 0f;
        bool GrantsPersistentInvisibility(Unit owner) => false;
        /// <summary>True while this ability shields <paramref name="owner"/>'s invisibility from True Sight (wards, Dust, reveal marks).</summary>
        bool IgnoresTrueSight(Unit owner) => false;
        bool GrantsCamouflage(Unit owner) => false;
        /// <summary>True when this camouflage source also evades non-direct AoE/skillshots (<see cref="Simulation.IsDirectOnlyFrom"/>). Defaults to <see cref="GrantsCamouflage"/>.</summary>
        bool GrantsCamouflageDirectOnly(Unit owner) => GrantsCamouflage(owner);
        bool HidesHealthFromEnemies(Unit owner) => false;
        /// <summary>Positive distance cap beyond which hostile unit-targeted abilities and items must walk closer before targeting <paramref name="owner"/>; negative means uncapped.</summary>
        float MaxHostileUnitTargetRange(Unit owner) => -1f;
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
        void OnTremorBurst(Simulation sim, Unit owner, Unit burster, Unit target, int stacks, ref TremorFlavor remainingFlavors, bool allowFriendly, bool forceScorch, TremorBurstPart part);
    }

    internal interface IProjectileReflector
    {
        bool TryReflectIncomingProjectile(Simulation sim, Unit owner, Projectile projectile, Vector2 contact, Vector2 targetPos);
    }

    /// <summary>Role interface for abilities whose parries/deflections aim the deflected attack at a chosen unit (e.g., an attacker's teammate).</summary>
    internal interface IParryRedirectAbility
    {
        bool TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget);
    }

    /// <summary>Role interface for defense abilities that modify or empower a projectile upon reflecting it.</summary>
    internal interface IParryProjectileHook
    {
        void OnDefenseParriedProjectile(Simulation sim, Unit parrier, Projectile projectile);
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
        void OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds);
    }

    /// <summary>Role interface for abilities that react when an allied hero takes damage from an enemy.</summary>
    internal interface IAllyDamageListener
    {
        void OnAllyHeroDamaged(Simulation sim, Unit owner, Unit allyVictim, Unit attacker, float damage);
    }

    /// <summary>Role interface for hero abilities that react whenever their owner deals damage to a hostile hero.</summary>
    internal interface IOwnerHeroDamageListener
    {
        void OnOwnerDealtHeroDamage(Simulation sim, Unit owner, Unit victimHero, float dealtDamage);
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
        IReadOnlyList<int> RoundRuleViolatorIds { get; }
    }

    /// <summary>Role interface for persistent spatial barriers (e.g. Bounded Fields) that intercept moving dashes and projectiles at their perimeter before attack hits/clashes resolve.</summary>
    internal interface ISpatialBarrierAbility
    {
        void ResolveSpatialBarrier(Simulation sim, Unit owner);
    }

    /// <summary>Role interface for dynamic world obstacles (drawn walls) and personal terrain-bypass corridors (erased paths).</summary>
    internal interface IDynamicTerrainAbility
    {
        bool HasDynamicObstacles { get; }
        bool HasTerrainBypassFor(Unit owner, Unit mover);
        bool IsPointInTerrainBypass(Unit owner, Unit mover, Vector2 point);
        bool TrySlideAlongTerrainBypass(Unit owner, Unit mover, Vector2 from, Vector2 goal, float budget, out Vector2 next);
        bool TryBuildTerrainBypassPath(Simulation sim, Unit owner, Unit mover, Vector2 from, Vector2 goal, System.Collections.Generic.List<Vector2> outWaypoints);
        bool TryCarveTerrainBypassOnDash(Simulation sim, Unit owner, Unit mover, Ability dashAbility, Vector2 from, Vector2 wallStop, Vector2 dir) => false;
        bool TraceDynamicObstacle(Simulation sim, Unit owner, Unit mover, Vector2 from, Vector2 to, float moverRadius, out Vector2 safe, out Vector2 normal);
        bool IsPointInsideDynamicObstacle(Unit owner, Unit mover, Vector2 point, float moverRadius) => false;
        bool TryBreachDynamicObstacle(Simulation sim, Unit owner, Unit mover, Vector2 from, Vector2 to, float moverRadius, int attackLevel, int attackLevelClampDelta = 0) => false;
    }

    /// <summary>Role interface for abilities supporting a freehand world-space ink/eraser drawing mode driven by <see cref="OrderKind.DrawStroke"/>.</summary>
    public interface IInkDrawingAbility
    {
        bool CanDrawStory(Simulation sim, Unit owner);
        float DrawCanvasRadius { get; }
        float EraserHalfWidth { get; }
        float WallHalfWidth { get; }
        float CurrentInk { get; }
        float MaxInk { get; }
        bool HandleDrawStroke(Simulation sim, Unit owner, Vector2 point, int op);
    }

    /// <summary>Snapshot of a caster-only overhead condition pip bar displayed above an opposing unit (e.g. lightning stacks).</summary>
    public readonly struct TargetConditionBarState
    {
        public readonly int MaxCount;
        public readonly int ActiveCount;
        public readonly byte ActiveMask;
        public readonly bool EmpoweredTier;
        public readonly bool MaxTier;

        public TargetConditionBarState(int maxCount, int activeCount, byte activeMask, bool empoweredTier, bool maxTier)
        {
            MaxCount = maxCount;
            ActiveCount = activeCount;
            ActiveMask = activeMask;
            EmpoweredTier = empoweredTier;
            MaxTier = maxTier;
        }
    }

    /// <summary>Role interface for abilities that render a private per-enemy condition bar above opposing units (visible only to the ability's owner).</summary>
    public interface ITargetConditionBarAbility
    {
        bool TryGetTargetConditionBar(Simulation sim, Unit owner, Unit target, out TargetConditionBarState state);
    }

    /// <summary>Snapshot of a center-outward posture/stagger bar shown above a unit's overhead health bar.</summary>
    public readonly struct TargetPostureBarState
    {
        public readonly float Fill01;
        public readonly bool Broken;
        public readonly string BrokenLabel;

        public TargetPostureBarState(float fill01, bool broken, string brokenLabel = null)
        {
            Fill01 = fill01;
            Broken = broken;
            BrokenLabel = brokenLabel;
        }
    }

    /// <summary>Role interface for abilities that render a Sekiro-style center-outward posture gauge above a target unit's HP bar.</summary>
    public interface ITargetPostureBarAbility
    {
        bool TryGetTargetPostureBar(Simulation sim, Unit owner, Unit target, out TargetPostureBarState state);
    }

    /// <summary>Extra circular sight spot contributed to team vision by an ability (e.g. planted scouting daggers).</summary>
    public readonly struct AbilityVisionSpot
    {
        public readonly int Key;
        public readonly Vector2 Position;
        public readonly float Radius;
        public readonly bool Unobstructed;

        public AbilityVisionSpot(int key, Vector2 position, float radius, bool unobstructed = false)
        {
            Key = key;
            Position = position;
            Radius = radius;
            Unobstructed = unobstructed;
        }
    }

    /// <summary>Role interface for abilities whose deployed objects/projectiles grant team sight.</summary>
    public interface ITeamVisionSpotsAbility
    {
        bool HasTeamVisionSpotAt(Simulation sim, Unit owner, Vector2 point);
        void CollectTeamVisionSpots(Simulation sim, Unit owner, List<AbilityVisionSpot> dest);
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
        bool AcceptsAllyAttackMoveFallback(Unit owner) => false;
        bool CanAllyInteract(Simulation sim, Unit owner, Unit ally);
        float AllyInteractiveZoneDistanceSq(Simulation sim, Unit owner, Unit ally, Vector2 point);
        int GetAllyInteractiveZones(Simulation sim, Unit owner, Unit ally, Span<Vector4> zones);
        bool TryAllyInteractGroundZone(Simulation sim, Unit owner, Unit ally, Vector2 point);
    }

    public enum PerceptionEffect : byte
    {
        None, Cursors, Health, FriendlyFire, Inventory, Doubles, Cooldowns, Circles, Sounds
    }

    public interface IPerceptionModifier
    {
        PerceptionEffect Effect { get; }
        int Seed { get; }
    }

    internal interface ITemporaryInventoryOrder
    {
        void Restore(Unit unit);
    }

    public static class Perception
    {
        public static IPerceptionModifier Find(Unit viewer, PerceptionEffect effect)
        {
            if (viewer == null || !viewer.IsAlive) return null;
            foreach (var modifier in viewer.modifiers)
                if (modifier is IPerceptionModifier active && active.Effect == effect && modifier.Remaining > 0f)
                    return active;
            return null;
        }

        public static bool HitsAllies(this Unit caster)
        {
            if (Find(caster, PerceptionEffect.FriendlyFire) != null)
                return true;
            if (caster == null || !caster.IsAlive) return false;
            var abs = caster.abilities;
            for (int i = 0; i < abs.Count; i++)
                if (abs[i] is ILocalIllusionAbility ill && ill.AllowsFriendlyFire(caster))
                    return true;
            return false;
        }

        public static int OwnerHeroId(this Unit unit)
        {
            if (unit == null) return -1;
            if (unit.Kind == UnitKind.Hero) return unit.Id;
            var hero = unit.ownerSim?.GetHero(unit);
            if (hero != null) return hero.Id;
            return unit.OwnerUnitId;
        }

        public static bool SharesOwner(this Unit a, Unit b)
        {
            if (a == null || b == null) return false;
            if (a == b) return true;
            int oa = a.OwnerHeroId();
            int ob = b.OwnerHeroId();
            return oa >= 0 && oa == ob;
        }

        public static bool IsHostile(this Unit a, Unit b) =>
            a != null && b != null && !a.SharesOwner(b)
            && (a.InFreeForAll || b.InFreeForAll || a.Team != b.Team);

        public static bool IsAlly(this Unit a, Unit b) =>
            a != null && b != null
            && (a.SharesOwner(b) || (!a.InFreeForAll && !b.InFreeForAll && a.Team == b.Team));

        public static bool IsSkillOpponent(this Unit caster, Unit target)
        {
            if (caster == null || target == null || caster.SharesOwner(target)) return false;
            int casterPossessedTeam = caster.PossessedAttackTeam;
            int targetPossessedTeam = target.PossessedAttackTeam;
            if (casterPossessedTeam >= 0 || targetPossessedTeam >= 0)
            {
                int casterEffTeam = casterPossessedTeam >= 0 ? casterPossessedTeam : caster.Team;
                int targetEffTeam = targetPossessedTeam >= 0 ? targetPossessedTeam : target.Team;
                bool hostile = caster.InFreeForAll || target.InFreeForAll || casterEffTeam != targetEffTeam;
                if (!hostile) return false;
                if (casterPossessedTeam >= 0)
                {
                    return !(target.SharesOwnerHealth && target.OwnerUnitId == caster.Id)
                        && target.Kind != UnitKind.Decoy
                        && target.Kind != UnitKind.Ward;
                }
                return true;
            }
            return caster.InFreeForAll || target.InFreeForAll || caster.Team != target.Team
                || (caster.HitsAllies()
                    && !(target.SharesOwnerHealth && target.OwnerUnitId == caster.Id)
                    && target.Kind != UnitKind.Master
                    && target.Kind != UnitKind.Decoy
                    && target.Kind != UnitKind.Ward);
        }
    }

    public enum CommandBookSlotStatus : byte
    {
        Empty = 0,
        Ready = 1,
        Spent = 2,
    }

    public readonly struct CommandBookRuleSlot
    {
        public readonly CommandBookSlotStatus Status;
        public readonly sbyte CondSlot;
        public readonly sbyte EffSlot;
        public readonly sbyte PowSlot;
        public readonly bool IsAuto;

        public CommandBookRuleSlot(CommandBookSlotStatus status, sbyte condSlot, sbyte effSlot, sbyte powSlot, bool isAuto = false)
        {
            Status = status;
            CondSlot = condSlot;
            EffSlot = effSlot;
            PowSlot = powSlot;
            IsAuto = isAuto;
        }

        public bool IsEmpty => Status == CommandBookSlotStatus.Empty;
        public bool IsReady => Status == CommandBookSlotStatus.Ready;
        public bool IsSpent => Status == CommandBookSlotStatus.Spent;
    }

    /// <summary>Snapshot of a word-drafting command book ability exposed hero-agnostically to HUD panels.</summary>
    public readonly struct CommandBookViewState
    {
        public readonly int OwnerUnitId;
        public readonly int OwnerTeam;
        public readonly int AbilityIndex;
        public readonly byte Cond0, Cond1, Cond2;
        public readonly byte Eff0, Eff1, Eff2;
        public readonly byte Pow0, Pow1, Pow2;
        public readonly byte UsedCondMask;
        public readonly byte UsedEffMask;
        public readonly byte UsedPowMask;
        public readonly CommandBookRuleSlot Slot0;
        public readonly CommandBookRuleSlot Slot1;
        public readonly CommandBookRuleSlot Slot2;
        public readonly sbyte ActiveSlot;
        public readonly int ActiveTargetUnitId;
        public readonly byte ActiveCondId;
        public readonly byte ActiveEffId;
        public readonly byte ActivePowId;
        public readonly int LastTriggeredTargetId;
        public readonly byte LastTriggeredCondId;
        public readonly byte LastTriggeredEffId;
        public readonly byte LastTriggeredPowId;
        public readonly float TriggerBannerRemaining;
        public readonly int TriggerSeq;
        public readonly float CooldownRemaining;
        public readonly float CastRange;
        public readonly float PerTargetCooldown;
        public readonly bool TargetsAllies;

        public CommandBookViewState(
            int ownerUnitId, int ownerTeam, int abilityIndex,
            byte cond0, byte cond1, byte cond2,
            byte eff0, byte eff1, byte eff2,
            byte pow0, byte pow1, byte pow2,
            byte usedCondMask, byte usedEffMask, byte usedPowMask,
            CommandBookRuleSlot slot0, CommandBookRuleSlot slot1, CommandBookRuleSlot slot2,
            sbyte activeSlot,
            int activeTargetUnitId, byte activeCondId, byte activeEffId, byte activePowId,
            int lastTriggeredTargetId, byte lastTriggeredCondId, byte lastTriggeredEffId, byte lastTriggeredPowId,
            float triggerBannerRemaining, int triggerSeq,
            float cooldownRemaining, float castRange, float perTargetCooldown,
            bool targetsAllies = false)
        {
            OwnerUnitId = ownerUnitId;
            OwnerTeam = ownerTeam;
            AbilityIndex = abilityIndex;
            Cond0 = cond0; Cond1 = cond1; Cond2 = cond2;
            Eff0 = eff0; Eff1 = eff1; Eff2 = eff2;
            Pow0 = pow0; Pow1 = pow1; Pow2 = pow2;
            UsedCondMask = usedCondMask;
            UsedEffMask = usedEffMask;
            UsedPowMask = usedPowMask;
            Slot0 = slot0;
            Slot1 = slot1;
            Slot2 = slot2;
            ActiveSlot = activeSlot;
            ActiveTargetUnitId = activeTargetUnitId;
            ActiveCondId = activeCondId;
            ActiveEffId = activeEffId;
            ActivePowId = activePowId;
            LastTriggeredTargetId = lastTriggeredTargetId;
            LastTriggeredCondId = lastTriggeredCondId;
            LastTriggeredEffId = lastTriggeredEffId;
            LastTriggeredPowId = lastTriggeredPowId;
            TriggerBannerRemaining = triggerBannerRemaining;
            TriggerSeq = triggerSeq;
            CooldownRemaining = cooldownRemaining;
            CastRange = castRange;
            PerTargetCooldown = perTargetCooldown;
            TargetsAllies = targetsAllies;
        }

        public CommandBookRuleSlot GetSlot(int index) => index == 0 ? Slot0 : (index == 1 ? Slot1 : Slot2);
        public byte GetCondId(int slot) => slot == 0 ? Cond0 : (slot == 1 ? Cond1 : Cond2);
        public byte GetEffId(int slot) => slot == 0 ? Eff0 : (slot == 1 ? Eff1 : Eff2);
        public byte GetPowId(int slot) => slot == 0 ? Pow0 : (slot == 1 ? Pow1 : Pow2);
        public bool IsCondUsed(int slot) => slot >= 0 && slot < 3 && (UsedCondMask & (1 << slot)) != 0;
        public bool IsEffUsed(int slot) => slot >= 0 && slot < 3 && (UsedEffMask & (1 << slot)) != 0;
        public bool IsPowUsed(int slot) => slot >= 0 && slot < 3 && (UsedPowMask & (1 << slot)) != 0;

        public int ReadySlotCount =>
            (Slot0.IsReady ? 1 : 0) + (Slot1.IsReady ? 1 : 0) + (Slot2.IsReady ? 1 : 0);

        /// <summary>True once all 3 rule slots in the current hand are already configured (Ready or Spent, none Empty).</summary>
        public bool AllSlotsConfigured => !Slot0.IsEmpty && !Slot1.IsEmpty && !Slot2.IsEmpty;

        public bool HasPrepared => ActiveSlot >= 0 && ActiveSlot < 3 && GetSlot(ActiveSlot).IsReady;
        public sbyte PreparedCondSlot => HasPrepared ? GetSlot(ActiveSlot).CondSlot : (sbyte)-1;
        public sbyte PreparedEffSlot => HasPrepared ? GetSlot(ActiveSlot).EffSlot : (sbyte)-1;
        public sbyte PreparedPowSlot => HasPrepared ? GetSlot(ActiveSlot).PowSlot : (sbyte)-1;
        public byte PreparedCondId => HasPrepared && PreparedCondSlot >= 0 ? GetCondId(PreparedCondSlot) : (byte)0;
        public byte PreparedEffId => HasPrepared && PreparedEffSlot >= 0 ? GetEffId(PreparedEffSlot) : (byte)0;
        public byte PreparedPowId => HasPrepared && PreparedPowSlot >= 0 ? GetPowId(PreparedPowSlot) : (byte)0;

        /// <summary>Returns the Ready slot index (0..2) that currently holds word <paramref name="wordSlot"/> in category (0=cond, 1=eff, 2=pow), or -1.</summary>
        public int FindOwnerReadySlot(int category, int wordSlot, int excludeRuleSlot = -1)
        {
            for (int s = 0; s < 3; s++)
            {
                if (s == excludeRuleSlot) continue;
                var sl = GetSlot(s);
                if (!sl.IsReady) continue;
                sbyte assigned = category == 0 ? sl.CondSlot : (category == 1 ? sl.EffSlot : sl.PowSlot);
                if (assigned == wordSlot) return s;
            }
            return -1;
        }

        public int RemainingCommands
        {
            get
            {
                int rem = 0;
                for (int i = 0; i < 3; i++)
                    if ((UsedCondMask & (1 << i)) == 0) rem++;
                return rem;
            }
        }
    }

    /// <summary>
    /// Role interface for abilities that open a word-drafting command book HUD to compose up to 3 secret conditional
    /// commands (first two manual, third auto-assembled from leftover words) and cast them onto enemy targets.
    /// </summary>
    public interface ICommandBookAbility
    {
        bool ShouldOpenCommandBookOnPress(Simulation sim, Unit caster);
        bool TryGetCommandBookState(Simulation sim, Unit owner, out CommandBookViewState state);
        bool TryPrepareBookCommand(Simulation sim, Unit owner, int slotIndex, int condSlot, int effSlot, int powSlot);
        bool TrySelectBookSlot(Simulation sim, Unit owner, int slotIndex);
        float TargetCooldownRemaining(int targetUnitId);
        float GetPowerDuration(byte powerId);
        float GetPowerDuration(byte powerId, Unit owner) => GetPowerDuration(powerId);
        /// <summary>True when this command book inscribes beneficial rules onto allied heroes instead of curses onto enemies.</summary>
        bool TargetsAllies(Unit caster) => false;
        /// <summary>True when this command book can currently be cast via hero portraits in the top bar (globally or within cast range).</summary>
        bool CanCastViaTopBar(Simulation sim, Unit caster) => false;
        /// <summary>True when this command book currently allows global top-bar casts on enemy heroes (ignoring fog and cast range).</summary>
        bool CanCastGloballyViaTopBar(Simulation sim, Unit caster) => false;
        /// <summary>True when <paramref name="target"/> is currently within top-bar cast range for this command book.</summary>
        bool IsTopBarTargetInRange(Simulation sim, Unit caster, Unit target) => true;
        /// <summary>True when <paramref name="target"/> can currently be targeted via the top bar (team, visibility, range unless global, cooldown).</summary>
        bool CanCastViaTopBarOn(Simulation sim, Unit caster, Unit target) => false;
        /// <summary>Remaining seconds of the global top-bar targeting window (0 when closed).</summary>
        float TopBarWindowRemaining(Simulation sim, Unit caster) => 0f;
        /// <summary>Forgiving cursor radius in game units for snapping to a nearby hero instead of opening the command book (0 = exact ray only).</summary>
        float CursorSnapRadius => 0f;
        /// <summary>True when casting the prepared command book applies to all valid targets around the caster rather than a single hovered unit.</summary>
        bool CastsAroundOwner(Unit caster) => false;
        /// <summary>True when at least one valid target is in area cast range and off per-target cooldown.</summary>
        bool HasAnyAreaTargetInRange(Simulation sim, Unit caster) => false;
        /// <summary>True when at least one visible enemy hero is in area cast range but blocked by per-target cooldown.</summary>
        bool HasAnyAreaEnemyOnCooldownInRange(Simulation sim, Unit caster, out float minRemaining)
        {
            minRemaining = 0f;
            return false;
        }
        /// <summary>True when at least one valid area target is in cast range but blocked by per-target cooldown.</summary>
        bool HasAnyAreaTargetOnCooldownInRange(Simulation sim, Unit caster, out float minRemaining) =>
            HasAnyAreaEnemyOnCooldownInRange(sim, caster, out minRemaining);
        /// <summary>Maximum simultaneous inscribed written rules allowed on a single enemy hero.</summary>
        int MaxRulesPerTarget(Unit caster) => 1;
        /// <summary>Returns the 0-based rule slot index (0..2) currently inscribed by <paramref name="owner"/> onto <paramref name="target"/>, or -1 if none.</summary>
        int GetInscribedRuleSlot(Unit owner, Unit target) => -1;
        /// <summary>Gets the 0-based rule slot, condition id, and effect id currently inscribed by <paramref name="owner"/> onto <paramref name="target"/>.</summary>
        bool TryGetInscribedRule(Unit owner, Unit target, out int slotIndex, out byte condId, out byte effId)
        {
            slotIndex = GetInscribedRuleSlot(owner, target);
            condId = 0;
            effId = 0;
            return slotIndex >= 0;
        }
        /// <summary>Returns up to 2 simultaneous inscribed rules (condition + effect pairs) by <paramref name="owner"/> on <paramref name="target"/>.</summary>
        int GetInscribedRules(Unit owner, Unit target, out byte cond1, out byte eff1, out byte cond2, out byte eff2)
        {
            cond2 = 0;
            eff2 = 0;
            if (TryGetInscribedRule(owner, target, out _, out cond1, out eff1) && cond1 != 0 && eff1 != 0)
                return 1;
            cond1 = 0;
            eff1 = 0;
            return 0;
        }
    }

    /// <summary>Logical QTE input key routed via <see cref="OrderKind.QteInput"/>.</summary>
    public enum QteKey : byte
    {
        None = 0,
        Q = 1,
        W = 2,
        E = 3,
        R = 4,
        Space = 5,
        F = 6,
        T = 7,
        C = 8,
        D = 9,
        /// <summary>Client-reported camera telemetry for local-illusion gaze challenges (camera panned safely away from silhouettes).</summary>
        CameraLookAway = 10,
        /// <summary>Client-reported camera telemetry for local-illusion gaze challenges (camera pulled back toward silhouettes).</summary>
        CameraLookAt = 11,
    }

    /// <summary>Active QTE prompt type shown by the HUD overlay.</summary>
    public enum QtePromptKind : byte
    {
        None = 0,
        TimingRing = 1,
        ClashMash = 2,
    }

    /// <summary>Result grade of the latest QTE prompt resolution.</summary>
    public enum QteJudge : byte
    {
        None = 0,
        Perfect = 1,
        Good = 2,
        Early = 3,
        Miss = 4,
        WrongKey = 5,
    }

    /// <summary>Tactical role of a timing-ring QTE beat so HUD reticles distinguish Defense, Offense, and Finisher exchanges.</summary>
    public enum QtePromptRole : byte
    {
        Defense = 0,
        Offense = 1,
        Finisher = 2,
    }

    /// <summary>Final resolution outcome of an isolated QTE trial.</summary>
    public enum QteTrialOutcome : byte
    {
        None = 0,
        Victory = 1,
        Failure = 2,
    }

    /// <summary>Hero-agnostic HUD snapshot of an active isolated QTE cinematic trial.</summary>
    public readonly struct QteTrialHudState
    {
        public readonly bool IsActive;
        public readonly byte BranchId;
        public readonly byte OpponentId;
        public readonly byte PhaseId;
        public readonly float PhaseElapsed;
        public readonly float PhaseDuration;
        public readonly QtePromptKind PromptKind;
        public readonly QteKey ExpectedKey;
        public readonly float WindowProgress;
        public readonly float SweetSpotCenter;
        public readonly float PerfectHalfWidth;
        public readonly float GoodHalfWidth;
        public readonly bool PromptResolved;
        public readonly QteJudge LastJudge;
        public readonly int JudgeSeq;
        public readonly int ClashTapSeq;
        public readonly float ClashMeter;
        public readonly int CompletedBeats;
        public readonly int TotalBeats;
        public readonly int PerfectCount;
        public readonly int MissCount;
        public readonly int MaxMisses;
        public readonly float ScreenAnchorX;
        public readonly float ScreenAnchorY;
        public readonly QteTrialOutcome Outcome;
        public readonly int FailStackPenalty;
        public readonly QtePromptRole PromptRole;

        public QteTrialHudState(
            bool isActive,
            byte branchId,
            byte opponentId,
            byte phaseId,
            float phaseElapsed,
            float phaseDuration,
            QtePromptKind promptKind,
            QteKey expectedKey,
            float windowProgress,
            float sweetSpotCenter,
            float perfectHalfWidth,
            float goodHalfWidth,
            bool promptResolved,
            QteJudge lastJudge,
            int judgeSeq,
            int clashTapSeq,
            float clashMeter,
            int completedBeats,
            int totalBeats,
            int perfectCount,
            int missCount,
            int maxMisses,
            float screenAnchorX,
            float screenAnchorY,
            QteTrialOutcome outcome,
            int failStackPenalty,
            QtePromptRole promptRole = QtePromptRole.Defense)
        {
            IsActive = isActive;
            BranchId = branchId;
            OpponentId = opponentId;
            PhaseId = phaseId;
            PhaseElapsed = phaseElapsed;
            PhaseDuration = phaseDuration;
            PromptKind = promptKind;
            ExpectedKey = expectedKey;
            WindowProgress = windowProgress;
            SweetSpotCenter = sweetSpotCenter;
            PerfectHalfWidth = perfectHalfWidth;
            GoodHalfWidth = goodHalfWidth;
            PromptResolved = promptResolved;
            LastJudge = lastJudge;
            JudgeSeq = judgeSeq;
            ClashTapSeq = clashTapSeq;
            ClashMeter = clashMeter;
            CompletedBeats = completedBeats;
            TotalBeats = totalBeats;
            PerfectCount = perfectCount;
            MissCount = missCount;
            MaxMisses = maxMisses;
            ScreenAnchorX = screenAnchorX;
            ScreenAnchorY = screenAnchorY;
            Outcome = outcome;
            FailStackPenalty = failStackPenalty;
            PromptRole = promptRole;
        }
    }

    /// <summary>Role interface for abilities that pull the caster into an isolated QTE trial with custom input interception and HUD overlay.</summary>
    public interface IQteTrialAbility
    {
        bool IsQteTrialActive(Unit caster);
        bool TryGetQteTrialState(Unit caster, out QteTrialHudState state);
        bool TryHandleQteInput(Simulation sim, Unit caster, QteKey key);
    }

    /// <summary>Active phase of an interactive reaction-duel standoff between a caster and a captured opponent.</summary>
    public enum StandoffDuelPhase : byte
    {
        None = 0,
        Waiting = 1,
        Flash = 2,
        Resolved = 3,
    }

    /// <summary>Resolved outcome of an interactive reaction-duel standoff.</summary>
    public enum StandoffDuelOutcome : byte
    {
        None = 0,
        VictimFalseStart = 1,
        CasterWon = 2,
        Clash = 3,
        VictimWon = 4,
    }

    /// <summary>Hero-agnostic HUD &amp; input snapshot of an active interactive reaction standoff duel.</summary>
    public readonly struct StandoffDuelState
    {
        public readonly bool IsActive;
        public readonly bool IsCaster;
        public readonly StandoffDuelPhase Phase;
        public readonly StandoffDuelOutcome Outcome;
        public readonly float PhaseElapsed;
        public readonly float PhaseDuration;
        public readonly float InputGraceRemaining;
        public readonly int BluffsRemaining;
        public readonly int BluffsMax;
        public readonly int BluffSeq;
        public readonly bool CasterReacted;
        public readonly bool VictimReacted;
        public readonly bool CasterEarlyFlinch;
        public readonly int CasterUnitId;
        public readonly int VictimUnitId;

        public StandoffDuelState(
            bool isActive,
            bool isCaster,
            StandoffDuelPhase phase,
            StandoffDuelOutcome outcome,
            float phaseElapsed,
            float phaseDuration,
            float inputGraceRemaining,
            int bluffsRemaining,
            int bluffsMax,
            int bluffSeq,
            bool casterReacted,
            bool victimReacted,
            bool casterEarlyFlinch,
            int casterUnitId,
            int victimUnitId)
        {
            IsActive = isActive;
            IsCaster = isCaster;
            Phase = phase;
            Outcome = outcome;
            PhaseElapsed = phaseElapsed;
            PhaseDuration = phaseDuration;
            InputGraceRemaining = inputGraceRemaining;
            BluffsRemaining = bluffsRemaining;
            BluffsMax = bluffsMax;
            BluffSeq = bluffSeq;
            CasterReacted = casterReacted;
            VictimReacted = victimReacted;
            CasterEarlyFlinch = casterEarlyFlinch;
            CasterUnitId = casterUnitId;
            VictimUnitId = victimUnitId;
        }
    }

    /// <summary>
    /// Role interface for abilities (caster side) and hold modifiers (victim side) participating in an interactive
    /// two-player reaction standoff duel routed through <see cref="OrderKind.QteInput"/>.
    /// </summary>
    public interface IStandoffDuelProvider
    {
        bool IsStandoffDuelActive(Simulation sim, Unit unit);
        bool TryGetStandoffDuelState(Simulation sim, Unit unit, out StandoffDuelState state);
        bool TryHandleStandoffInput(Simulation sim, Unit unit, QteKey key);
    }

    /// <summary>Semantic hint code for local-only hallucination / perception-distortion overlays (text resolved in View).</summary>
    public enum LocalIllusionHint : byte
    {
        None = 0,
        Chairs = 1,
        HeartbeatCalm = 2,
        HeartbeatCalming = 3,
        AllyParanoia = 4,
        FakeGank = 5,
        PhantomNanaya = 6,
        SkillObsession = 7,
        MirrorControls = 8,
        SilhouetteGaze = 9,
        SilhouetteGazeSafe = 10,
        MansionFlashback = 11,
        BloodEclipse = 12,
        AnemiaAttack = 13,
        StreetBlackout = 14,
        AnemiaPutGlassesOn = 15,
        HostileAllies = 16,
    }

    /// <summary>Hero-agnostic snapshot of local-only perception hallucinations and non-blocking field QTE prompts.</summary>
    public readonly struct LocalIllusionState
    {
        public readonly bool Active;
        public readonly bool ReplacePropsWithChairs;
        public readonly float ChairStrain01;
        public readonly int ChairsStacksGained;
        public readonly int ChairsStacksMax;
        public readonly float AudioMuffle01;
        public readonly float HeartbeatIntensity01;
        public readonly bool HeartbeatCalming;
        public readonly bool HasPhantomMinimap;
        public readonly Vector2 PhantomMinimapPos;
        public readonly bool HasPhantomUnit;
        public readonly Vector2 PhantomUnitPos;
        public readonly int PhantomMimicUnitId;
        public readonly float PhantomUnitAlpha;
        public readonly int HostileDisguiseUnitId;
        public readonly float ParanoiaStrain01;
        public readonly bool CursorPullActive;
        public readonly Vector2 CursorPullTargetPos;
        public readonly float CursorPullStrength01;
        public readonly bool CameraFocusActive;
        public readonly Vector2 CameraFocusPos;
        public readonly float CameraFocusZoom;
        public readonly float CameraFocusWeight;
        public readonly float DeathLinesIntensity01;
        public readonly bool HasDeathLinesTarget;
        public readonly Vector2 DeathLinesTargetPos;
        public readonly bool FieldQteActive;
        public readonly bool FieldQteBlocksSkillKeys;
        public readonly QteKey FieldQteExpectedKey;
        public readonly float FieldQteProgress;
        public readonly float FieldQteSweetSpot;
        public readonly QteJudge FieldQteLastJudge;
        public readonly int FieldQteJudgeSeq;
        public readonly Vector2 FieldQteWorldAnchor;
        public readonly bool FieldQteHasWorldAnchor;
        public readonly QteKey FieldQteExpectedKey2;
        public readonly bool FieldQteKey1Done;
        public readonly bool FieldQteKey2Done;
        public readonly Vector2 FieldQteWorldAnchor2;
        public readonly bool FieldQteHasWorldAnchor2;
        public readonly LocalIllusionHint Hint;
        public readonly float HintProgress01;
        public readonly int ReplaceSkillIconsAbilityIndex;
        public readonly bool SkillPressGraceActive;
        public readonly bool ForbidSkillPressActive;
        public readonly bool MirrorMoveWarnActive;
        public readonly bool MirrorMoveActive;
        public readonly float ChromaticShift01;
        public readonly bool SchizoRouteAmbient;
        public readonly float MadnessLevel01;
        public readonly bool ChairsCombatPaused;
        public readonly bool HasNearestChair;
        public readonly Vector2 NearestChairPos;
        public readonly float ChairDangerRadius;
        public readonly float CameraOrbitYawDegrees;
        public readonly float SilhouetteBlend01;
        public readonly bool CameraPullActive;
        public readonly Vector2 CameraPullTargetPos;
        public readonly float CameraPullStrength01;
        public readonly float SilhouetteSafeDist;
        public readonly bool MansionFlashbackActive;
        public readonly Vector2 MansionVisualPos;
        public readonly float MansionVisualElevation;
        public readonly bool HideMinimap;
        public readonly float WorldDerealization01;
        public readonly bool BloodEclipseActive;
        public readonly float BloodEclipse01;
        public readonly float AnemiaIntensity01;
        public readonly bool GlassesOffActive;
        public readonly bool StreetBlackoutActive;
        public readonly float StreetBlackout01;
        public readonly Vector2 StreetBlackoutLampPos;
        public readonly float StreetBlackoutSafeRadius;
        public readonly float PhantomUnitCastProgress01;
        public readonly bool PhantomUnitGlitch;
        /// <summary>When true, View atmosphere/overlay snaps crisply to each beat without slow damping or camera roll.</summary>
        public readonly bool SnapAtmosphere;
        /// <summary>When true, every allied unit (except self, own Master/Stand, and Wards) is locally perceived as an enemy and can be attacked.</summary>
        public readonly bool AllAlliesHostile;
        /// <summary>When true, the anti-misclick grace telegraph before friendly fire arms is active (allies already disguise &amp; flicker red, but cannot be harmed yet).</summary>
        public readonly bool HostileAlliesWarnActive;
        /// <summary>Intensity [0..1] of local crimson silhouette flickering on hostile-perceived allies.</summary>
        public readonly float HostileAllySilhouetteFlicker01;

        public bool IsUnitDisguisedAsHostile(Unit viewer, Unit target)
        {
            if (!Active || viewer == null || target == null || target.Id == viewer.Id)
                return false;
            if (HostileDisguiseUnitId == target.Id)
                return true;
            if (AllAlliesHostile && target.Team == viewer.Team
                && !(target.SharesOwnerHealth && target.OwnerUnitId == viewer.Id)
                && target.Kind != UnitKind.Master
                && target.Kind != UnitKind.Decoy
                && target.Kind != UnitKind.Ward)
                return true;
            return false;
        }

        public LocalIllusionState(
            bool active,
            bool replacePropsWithChairs,
            float chairStrain01,
            int chairsStacksGained,
            int chairsStacksMax,
            float audioMuffle01,
            float heartbeatIntensity01,
            bool heartbeatCalming,
            bool hasPhantomMinimap,
            Vector2 phantomMinimapPos,
            bool hasPhantomUnit,
            Vector2 phantomUnitPos,
            int phantomMimicUnitId,
            float phantomUnitAlpha,
            int hostileDisguiseUnitId,
            float paranoiaStrain01,
            bool cursorPullActive,
            Vector2 cursorPullTargetPos,
            float cursorPullStrength01,
            bool cameraFocusActive,
            Vector2 cameraFocusPos,
            float cameraFocusZoom,
            float cameraFocusWeight,
            float deathLinesIntensity01,
            bool hasDeathLinesTarget,
            Vector2 deathLinesTargetPos,
            bool fieldQteActive,
            bool fieldQteBlocksSkillKeys,
            QteKey fieldQteExpectedKey,
            float fieldQteProgress,
            float fieldQteSweetSpot,
            QteJudge fieldQteLastJudge,
            int fieldQteJudgeSeq,
            Vector2 fieldQteWorldAnchor,
            bool fieldQteHasWorldAnchor,
            LocalIllusionHint hint,
            float hintProgress01,
            int replaceSkillIconsAbilityIndex = -1,
            bool skillPressGraceActive = false,
            bool forbidSkillPressActive = false,
            bool mirrorMoveWarnActive = false,
            bool mirrorMoveActive = false,
            float chromaticShift01 = 0f,
            bool schizoRouteAmbient = false,
            float madnessLevel01 = 0f,
            bool chairsCombatPaused = false,
            bool hasNearestChair = false,
            Vector2 nearestChairPos = default,
            float chairDangerRadius = 0f,
            float cameraOrbitYawDegrees = 0f,
            float silhouetteBlend01 = 0f,
            bool cameraPullActive = false,
            Vector2 cameraPullTargetPos = default,
            float cameraPullStrength01 = 0f,
            float silhouetteSafeDist = 0f,
            bool mansionFlashbackActive = false,
            Vector2 mansionVisualPos = default,
            float mansionVisualElevation = 0f,
            bool hideMinimap = false,
            float worldDerealization01 = 0f,
            bool bloodEclipseActive = false,
            float bloodEclipse01 = 0f,
            float anemiaIntensity01 = 0f,
            bool glassesOffActive = false,
            bool streetBlackoutActive = false,
            float streetBlackout01 = 0f,
            Vector2 streetBlackoutLampPos = default,
            float streetBlackoutSafeRadius = 0f,
            float phantomUnitCastProgress01 = 0f,
            bool phantomUnitGlitch = false,
            bool snapAtmosphere = false,
            QteKey fieldQteExpectedKey2 = QteKey.None,
            bool fieldQteKey1Done = false,
            bool fieldQteKey2Done = false,
            Vector2 fieldQteWorldAnchor2 = default,
            bool fieldQteHasWorldAnchor2 = false,
            bool allAlliesHostile = false,
            float hostileAllySilhouetteFlicker01 = 0f,
            bool hostileAlliesWarnActive = false)
        {
            Active = active;
            ReplacePropsWithChairs = replacePropsWithChairs;
            ChairStrain01 = chairStrain01;
            ChairsStacksGained = chairsStacksGained;
            ChairsStacksMax = chairsStacksMax;
            AudioMuffle01 = audioMuffle01;
            HeartbeatIntensity01 = heartbeatIntensity01;
            HeartbeatCalming = heartbeatCalming;
            HasPhantomMinimap = hasPhantomMinimap;
            PhantomMinimapPos = phantomMinimapPos;
            HasPhantomUnit = hasPhantomUnit;
            PhantomUnitPos = phantomUnitPos;
            PhantomMimicUnitId = phantomMimicUnitId;
            PhantomUnitAlpha = phantomUnitAlpha;
            HostileDisguiseUnitId = hostileDisguiseUnitId;
            ParanoiaStrain01 = paranoiaStrain01;
            CursorPullActive = cursorPullActive;
            CursorPullTargetPos = cursorPullTargetPos;
            CursorPullStrength01 = cursorPullStrength01;
            CameraFocusActive = cameraFocusActive;
            CameraFocusPos = cameraFocusPos;
            CameraFocusZoom = cameraFocusZoom;
            CameraFocusWeight = cameraFocusWeight;
            DeathLinesIntensity01 = deathLinesIntensity01;
            HasDeathLinesTarget = hasDeathLinesTarget;
            DeathLinesTargetPos = deathLinesTargetPos;
            FieldQteActive = fieldQteActive;
            FieldQteBlocksSkillKeys = fieldQteBlocksSkillKeys;
            FieldQteExpectedKey = fieldQteExpectedKey;
            FieldQteProgress = fieldQteProgress;
            FieldQteSweetSpot = fieldQteSweetSpot;
            FieldQteLastJudge = fieldQteLastJudge;
            FieldQteJudgeSeq = fieldQteJudgeSeq;
            FieldQteWorldAnchor = fieldQteWorldAnchor;
            FieldQteHasWorldAnchor = fieldQteHasWorldAnchor;
            FieldQteExpectedKey2 = fieldQteExpectedKey2;
            FieldQteKey1Done = fieldQteKey1Done;
            FieldQteKey2Done = fieldQteKey2Done;
            FieldQteWorldAnchor2 = fieldQteWorldAnchor2;
            FieldQteHasWorldAnchor2 = fieldQteHasWorldAnchor2;
            Hint = hint;
            HintProgress01 = hintProgress01;
            ReplaceSkillIconsAbilityIndex = replaceSkillIconsAbilityIndex;
            SkillPressGraceActive = skillPressGraceActive;
            ForbidSkillPressActive = forbidSkillPressActive;
            MirrorMoveWarnActive = mirrorMoveWarnActive;
            MirrorMoveActive = mirrorMoveActive;
            ChromaticShift01 = chromaticShift01;
            SchizoRouteAmbient = schizoRouteAmbient;
            MadnessLevel01 = madnessLevel01;
            ChairsCombatPaused = chairsCombatPaused;
            HasNearestChair = hasNearestChair;
            NearestChairPos = nearestChairPos;
            ChairDangerRadius = chairDangerRadius;
            CameraOrbitYawDegrees = cameraOrbitYawDegrees;
            SilhouetteBlend01 = silhouetteBlend01;
            CameraPullActive = cameraPullActive;
            CameraPullTargetPos = cameraPullTargetPos;
            CameraPullStrength01 = cameraPullStrength01;
            SilhouetteSafeDist = silhouetteSafeDist;
            MansionFlashbackActive = mansionFlashbackActive;
            MansionVisualPos = mansionVisualPos;
            MansionVisualElevation = mansionVisualElevation;
            HideMinimap = hideMinimap;
            WorldDerealization01 = worldDerealization01;
            BloodEclipseActive = bloodEclipseActive;
            BloodEclipse01 = bloodEclipse01;
            AnemiaIntensity01 = anemiaIntensity01;
            GlassesOffActive = glassesOffActive;
            StreetBlackoutActive = streetBlackoutActive;
            StreetBlackout01 = streetBlackout01;
            StreetBlackoutLampPos = streetBlackoutLampPos;
            StreetBlackoutSafeRadius = streetBlackoutSafeRadius;
            PhantomUnitCastProgress01 = phantomUnitCastProgress01;
            PhantomUnitGlitch = phantomUnitGlitch;
            SnapAtmosphere = snapAtmosphere;
            AllAlliesHostile = allAlliesHostile;
            HostileAlliesWarnActive = hostileAlliesWarnActive;
            HostileAllySilhouetteFlicker01 = hostileAllySilhouetteFlicker01;
        }
    }

    /// <summary>Role interface for local-only hallucination states (prop swap, audio muffle, fake minimap dots, hostile ally bars, and field QTE prompts).</summary>
    public interface ILocalIllusionAbility
    {
        bool TryGetLocalIllusionState(Unit caster, out LocalIllusionState state);
        bool TryHandleFieldQteInput(Simulation sim, Unit caster, QteKey key);
        void OnHallucinationSquashLanded(Simulation sim, Unit owner, bool hitOwner, bool directHit, bool isBigBob, Vector2 landPos);
        bool RevealsInvisibleStalkers(Unit caster);
        bool AllowsFriendlyFire(Unit caster) => false;
    }

    /// <summary>
    /// Hero-agnostic packing of 3D building surface metadata (walkable roof perch vs. exterior wall-cling/wall-kick,
    /// height above ground in sim units, and outward horizontal wall normal) into <see cref="Order.CastVector"/>'s
    /// finite float <c>Angle</c> field (bit-exact in IEEE-754 float32 across network and snapshot replay).
    /// </summary>
    public static class BuildingSurfacePacking
    {
        const int AngleBuckets = 512;
        const int NoNormalBin = 511;
        const int NormalSteps = 510; // ~0.706 deg resolution across [-pi, pi)

        public static float Pack(float heightUnits, bool isWallCling, Vector2 outwardNormal)
        {
            int h = Math.Clamp((int)MathF.Round(heightUnits), 1, 4095);
            int aBin = NoNormalBin;
            if (outwardNormal.LengthSquared() > 1e-4f)
            {
                float rad = MathF.Atan2(outwardNormal.Y, outwardNormal.X);
                float norm01 = (rad + MathF.PI) / (2f * MathF.PI);
                aBin = (int)MathF.Round(norm01 * NormalSteps) % NormalSteps;
                if (aBin < 0) aBin += NormalSteps;
            }
            int packed = h * AngleBuckets + aBin;
            return isWallCling ? -packed : packed;
        }

        public static bool TryUnpack(
            CastTarget target,
            out float heightUnits,
            out bool isWallCling,
            out Vector2 outwardNormal,
            out bool hasNormal)
        {
            heightUnits = 0f;
            isWallCling = false;
            outwardNormal = default;
            hasNormal = false;

            if (!float.IsFinite(target.Angle) || target.Angle == 0f)
                return false;

            if (target.IsVector)
            {
                isWallCling = target.Angle < 0f;
                int mag = (int)MathF.Round(MathF.Abs(target.Angle));
                int h = mag / AngleBuckets;
                int aBin = mag % AngleBuckets;
                if (h <= 0 || h > 4095) return false;
                heightUnits = h;
                if (aBin >= 0 && aBin < NormalSteps)
                {
                    float rad = (aBin / (float)NormalSteps) * (2f * MathF.PI) - MathF.PI;
                    outwardNormal = new Vector2(MathF.Cos(rad), MathF.Sin(rad));
                    hasNormal = true;
                }
                return true;
            }

            // Legacy / Core-test Order.CastLine(slot, point, height): plain positive height in sim units.
            if (target.Angle > 0f && target.Angle <= 4095f)
            {
                heightUnits = target.Angle;
                isWallCling = false;
                return true;
            }
            return false;
        }
    }

    /// <summary>Role interface for abilities that target solid Fuyuki buildings via <see cref="MapNavGrid.Buildings"/> (with optional ground fallback).</summary>
    public interface IBuildingTargetAbility
    {
        float BuildingCastRange(Unit caster);
        bool BuildingAllowsGroundFallback(Unit caster) => false;
        bool BuildingPrefersWallKick(Unit caster) => false;
        Vector2 BuildingRangeOrigin(Unit caster) => caster?.Position ?? default;
        bool ShouldHighlightBuildings(Simulation sim, Unit caster) => true;
        bool IsBuildingTargetValid(Simulation sim, Unit caster, int buildingId, out string rejectReason);
    }

    /// <summary>Role interface for elevated wall-bounce route-planning abilities exposing committed 3D nodes for HUD/world preview.</summary>
    public interface IWallChainPreviewAbility
    {
        bool IsWallChainPlanning(Unit caster);
        bool IsWallChainClosed(Unit caster);
        /// <summary>True while another wall-bounce node can still be appended before the chain must dive to ground.</summary>
        bool CanAddWallChainBounce(Unit caster) => !IsWallChainClosed(caster);
        /// <summary>True when <paramref name="ability"/> is the chain's launch/final-dive order rather than a bounce-append or unrelated skill.</summary>
        bool IsWallChainReleaseAbility(Unit caster, Ability ability) => false;
        float WallChainBounceRange(Unit caster);
        float WallChainFinalDiveRange(Unit caster) => WallChainBounceRange(caster);
        /// <summary>Writes committed chain nodes into <paramref name="nodes"/> (X/Y = sim XY, Z = height above ground in sim units, W = 1 wall / 0 ground).</summary>
        int GetWallChainNodes(Unit caster, Span<Vector4> nodes);
        /// <summary>Writes per-node outward wall normal (X/Y = sim normal, zero for roof/ground) and wall-cling flag (Z = 1 wall-cling/kick, 0 roof/ground).</summary>
        int GetWallChainNodeNormals(Unit caster, Span<Vector3> normals) => 0;
        /// <summary>Resolves the actual walkable street landing point for a final dive aimed at <paramref name="aimPoint"/> (clamped and settled outside buildings).</summary>
        bool TryResolveWallChainGroundLanding(Simulation sim, Unit caster, Vector2 aimPoint, out Vector2 landPoint)
        {
            landPoint = aimPoint;
            return false;
        }
        /// <summary>Finds a visible enemy unit that will be auto-targeted/intercepted along a planned wall-bounce or final-dive segment.</summary>
        bool TryGetWallChainSegmentStrikeTarget(Simulation sim, Unit caster, Vector2 fromPos, Vector2 toPos, bool toWall, out int targetUnitId, out Vector2 targetPos)
        {
            targetUnitId = -1;
            targetPos = default;
            return false;
        }
    }

    /// <summary>
    /// Notified on both sides of every resolved clash; <paramref name="ownAbility"/> is the owner's clashing ability or
    /// defense source (null when unknown: item defenses, a parried projectile now owned by its parrier).
    /// Runs on the authority and the client mirror alike (keep it deterministic). Attack-vs-attack outcomes arrive after
    /// the whole clash pass (<c>Simulation.ResolveAttackClashes</c>); attack-vs-defense outcomes arrive at once, right
    /// after the defense resolved (like <see cref="Ability.OnDefenseParried"/>).
    /// </summary>
    internal interface IClashOutcomeListener
    {
        void OnClashOutcome(Simulation sim, Unit owner, Ability ownAbility, in ClashInfo info);
    }

    /// <summary>
    /// Evasion / counter-strike hook, asked (authority only, inside <see cref="Simulation.ApplyDamage"/>) before an enemy
    /// skill hit damages the owner. Return true to negate the hit (0 damage, no on-damage callbacks); otherwise
    /// <paramref name="amount"/> may be scaled (graze) before damage multipliers. Only for
    /// <see cref="DamageSourceKind.Ability"/>, and for items if <see cref="InterceptsItems"/>: never for damage over time,
    /// basic attacks, procs or Master skills, and never for Master owners.
    /// </summary>
    internal interface IIncomingHitInterceptor
    {
        /// <summary>Asked about item hits too: no ability and no cast behind them, the LVL is known for a thrown item only.</summary>
        bool InterceptsItems => false;
        bool InterceptHit(Simulation sim, Unit owner, in IncomingHit hit, ref float amount);
        /// <summary>True when the specific enemy ability cast (<paramref name="abilityIndex"/>, <paramref name="cast"/>) was intercepted this tick (and should drop follow-up statuses/CC).</summary>
        bool BlocksSameTickAbilityFollowUp(Simulation sim, Unit owner, Unit attacker, int abilityIndex, in CastRef cast, bool includeGraze) => false;
    }

    /// <summary>
    /// Evasion of skill control: asked (authority only) before an enemy skill stuns or knocks back the owner, so a
    /// skill that pushes or holds without a damaging hit can still be read. Return true to negate that control.
    /// After a damaging hit it is asked again with the same <see cref="IncomingHit.Cast"/>: remember the verdict.
    /// Only control whose ability is known (the caller's source, the ability whose hook is running, or a skill
    /// executed this tick); never for damage over time, items, Master skills or Master owners.
    /// </summary>
    internal interface IIncomingControlInterceptor
    {
        bool InterceptControl(Simulation sim, Unit owner, in IncomingHit hit);
    }

    /// <summary>
    /// A dash that slips past an opposing attack instead of clashing with it: asked (authority only) by every ability of the
    /// dashing unit when their contact is about to be judged. True = neither side is cancelled and the pair never clashes again.
    /// The opposing attack may still reach the dasher, so the same ability answers its hit (<see cref="IIncomingHitInterceptor"/>).
    /// Both LVLs are the ones the clash would compare.
    /// </summary>
    internal interface IClashEvader
    {
        bool EvadesClash(Simulation sim, Unit owner, int ownLevel, Unit opponent, int opponentAbility, in CastRef opponentCast, int opponentLevel);
    }

    /// <summary>
    /// Attack that is never cancelled by a lost or tied clash: the dash goes on, and a lost clash scales its
    /// remaining damage by <see cref="DashState.ClashDamageScale"/> (the ability applies it to its own hits).
    /// Also against defenses: a block or parry neither stops nor reflects it, but that defender is not hit.
    /// Each opposing attack is resolved once per dash. The opponent resolves as usual.
    /// </summary>
    internal interface IUnbreakableAttack
    {
        bool IsUnbreakable(Unit caster, DashState dash);
        /// <summary>Damage scale applied to the dash after a lost clash (e.g. 0.5).</summary>
        float LostClashDamageScale(Unit caster, DashState dash);
    }


    /// <summary>A dash with <see cref="DashParams.StopOnHit"/> that stops only at some of the units it hits and runs through the rest.</summary>
    internal interface IDashStopFilter
    {
        bool DashStopsAt(Unit caster, DashState dash, Unit target);
    }

    /// <summary>
    /// A cast that stuns and silences do not prevent, e.g. the next strike of a series already running. Holds that also
    /// block actions and undispellable stuns (enemy combos) still do: ask <see cref="Simulation.CanCastThroughControl"/>.
    /// </summary>
    public interface ICastsThroughControl
    {
        bool CastsThroughControl(Unit caster);
    }

    /// <summary>
    /// The owner's damage killed <paramref name="victim"/> (enemy heroes only; the owner is the attacking hero, also for
    /// its summons). Called once, after the kill: the victim is dead and <see cref="SimEventKind.HeroKilled"/> is emitted.
    /// <paramref name="abilityIndex"/> is the victim's last damage code (<see cref="Unit.LastDamageAbilityCode"/>, negative for items).
    /// </summary>
    internal interface IKillListener
    {
        void OnOwnerKilledUnit(Simulation sim, Unit owner, Unit victim, int abilityIndex);
    }

    /// <summary>
    /// The owner's basic attack instead of the shared one hit of <see cref="Unit.Agility"/>: several hits per swing, their share of damage,
    /// its pace and what a hit adds. Read on the authority and the client mirror alike (keep it deterministic).
    /// Wards are still struck by the shared rule.
    /// </summary>
    internal interface IBasicAttackOverride
    {
        int BasicHitCount { get; }
        /// <summary>Seconds from the start of the swing to hit <paramref name="hit"/> (0-based, ascending) at pace 1.</summary>
        float BasicHitAt(int hit);
        /// <summary>Share of the attacker's Agility this hit deals.</summary>
        float BasicHitDamage(int hit);
        /// <summary>1 = the shared pace; shortens the swing and the pause after it.</summary>
        float BasicAttackRate(Unit owner);
        /// <summary>A hit in reach. <paramref name="blocked"/>: no damage came through (intercepted, untouchable); authority only.</summary>
        void OnBasicHit(Simulation sim, Unit owner, Unit target, int hit, bool blocked);
        /// <summary>From how far the next attack on <paramref name="target"/> (never a ward) may start.</summary>
        float BasicReach(Unit owner, Unit target) => Simulation.WardAttackRange;
        /// <summary>True = the owner attacked in its own way (a dash) instead of the swing; the shared pause follows.</summary>
        bool TryBeginBasic(Simulation sim, Unit owner, Unit target) => false;
    }

    /// <summary>Ability whose chain is pressed on a timing scale; the HUD draws it for the owner.</summary>
    internal interface IRhythmScale
    {
        /// <summary>False at rest; the length, the rounds and the streak are filled anyway.</summary>
        bool TryGetRhythmScale(Unit owner, out RhythmScaleState state);
        Ability StrikingOnBeat(Unit owner);
        /// <summary>Matches a local slot press against the running scale (for instant remote HUD feedback).</summary>
        bool TryMatchScalePress(Unit owner, Ability pressed, in RhythmScaleState state, out Ability matchedSlot, out bool inZone)
        {
            matchedSlot = null;
            inZone = false;
            return false;
        }
    }

    /// <summary>
    /// Role interface for abilities that capture an on-demand authoritative world checkpoint
    /// (<see cref="Simulation.CaptureWorldRewindCheckpoint"/>) and rewind combat state back to it
    /// while keeping <see cref="Simulation.Tick"/> monotonic.
    /// </summary>
    public interface IWorldRewindProvider
    {
        void OnWorldRewound(Simulation sim, Unit owner, float rewoundSeconds);
    }

    /// <summary>Phase of the horror Strashilka stalker encounter inside a Void Mansion.</summary>
    public enum VoidStrashilkaPhase : byte
    {
        Inactive = 0,
        Stalking = 1,
        Jumpscare = 2,
    }

    /// <summary>Behavioral stage of the Void Mansion Squash Stalker ("Кабачок").</summary>
    public enum VoidSquashStage : byte
    {
        Stalking = 0,
        Looking = 1,
        PreLaunch = 2,
        Slamming = 3,
        Slammed = 4,
    }

    /// <summary>Behavioral stage of the Void Mansion 2D chasing apparition (Nextbot).</summary>
    public enum VoidNextbotStage : byte
    {
        Stalking = 0,
        Chasing = 1,
        Jumpscare = 2,
    }

    /// <summary>Hero-agnostic view snapshot of a personal black-void trail event (e.g. Round 8 hidden trail).</summary>
    public readonly struct VoidTrialViewState
    {
        public readonly bool Active;
        public readonly bool RevealTrail;
        public readonly bool Escaped;
        public readonly bool Failed;
        public readonly Vector2 ArenaCenter;
        public readonly float ArenaRadius;
        public readonly Vector2 ExitPosition;
        public readonly float ExitRadius;
        public readonly float TimeRemaining;
        public readonly float Duration;
        public readonly int FurthestWaypointIndex;
        public readonly int WaypointCount;
        public readonly int ToggleSlotIndex;
        public readonly int PhantomsHitCount;
        public readonly int ShardsCollectedThisTrial;
        public readonly int TotalMemoryShards;
        public readonly int ShardCount;
        public readonly bool KeyCollected;
        public readonly Vector2 KeyPosition;
        public readonly float KeyElevationY;
        public readonly int KeyWaypointIndex;
        public readonly float ExitLockedNoticeRemaining;
        public readonly float VisionRadius;
        public readonly float MaxVisionRadius;
        public readonly float VisionFraction01;
        public readonly float EyesCooldownRemaining;
        public readonly float EyesCooldownTotal;
        public readonly VoidStrashilkaPhase StrashilkaPhase;
        public readonly Vector2 StrashilkaPosition;
        public readonly Vector2 StrashilkaFacing;
        public readonly float StrashilkaElapsed;
        public readonly float StrashilkaStareProgress01;
        public readonly bool IsCrouching;
        public readonly bool IsSprinting;
        public readonly float SprintStamina01;
        public readonly float ExitUnlockProgress01;
        public readonly bool SanctuaryActive;
        public readonly Vector2 SanctuaryPosition;
        public readonly float SanctuaryElevationY;
        public readonly int SlammedTrapDoorIndex;
        public readonly float SlammedTrapRemaining;
        public readonly ushort WarpSeq;
        public readonly Vector2 WarpExitFacing;
        public readonly int SequenceDoorCount;
        public readonly int SequenceTraversedCount;
        public readonly int SequenceLockedCount;
        public readonly sbyte LastTraversedSequenceStep;
        public readonly bool SquashActive;
        public readonly Vector2 SquashPosition;
        public readonly Vector2 SquashFacing;
        public readonly float SquashElevationY;
        public readonly float SquashHop01;
        public readonly float SquashAnticipation01;
        public readonly float SquashSlamPulse01;
        public readonly VoidSquashStage SquashStage;
        public readonly float SquashStageProgress01;
        public readonly bool EscapeCountdownActive;
        public readonly float EscapeTimeRemaining;
        public readonly float EscapeDuration;
        public readonly int MadnessStacks;
        public readonly int MadnessMaxStacks;
        public readonly int MadnessTier1Threshold;
        public readonly int MadnessTier2Threshold;
        public readonly bool NextbotActive;
        public readonly VoidNextbotStage NextbotStage;
        public readonly Vector2 NextbotPosition;
        public readonly Vector2 NextbotFacing;
        public readonly float NextbotElevationY;
        public readonly float NextbotSpeed;
        public readonly float NextbotJumpscareElapsed;

        public VoidTrialViewState(
            bool active,
            bool revealTrail,
            bool escaped,
            bool failed,
            Vector2 arenaCenter,
            float arenaRadius,
            Vector2 exitPosition,
            float exitRadius,
            float timeRemaining,
            float duration,
            int furthestWaypointIndex,
            int waypointCount,
            int toggleSlotIndex,
            int phantomsHitCount = 0,
            int shardsCollectedThisTrial = 0,
            int totalMemoryShards = 0,
            int shardCount = 0,
            bool keyCollected = false,
            Vector2 keyPosition = default,
            float keyElevationY = 0f,
            int keyWaypointIndex = -1,
            float exitLockedNoticeRemaining = 0f,
            float visionRadius = 1200f,
            float maxVisionRadius = 1200f,
            float visionFraction01 = 1f,
            float eyesCooldownRemaining = 0f,
            float eyesCooldownTotal = 5f,
            VoidStrashilkaPhase strashilkaPhase = VoidStrashilkaPhase.Inactive,
            Vector2 strashilkaPosition = default,
            Vector2 strashilkaFacing = default,
            float strashilkaElapsed = 0f,
            float strashilkaStareProgress01 = 0f,
            bool isCrouching = false,
            bool isSprinting = false,
            float sprintStamina01 = 1f,
            float exitUnlockProgress01 = 0f,
            bool sanctuaryActive = false,
            Vector2 sanctuaryPosition = default,
            float sanctuaryElevationY = 0f,
            int slammedTrapDoorIndex = -1,
            float slammedTrapRemaining = 0f,
            ushort warpSeq = 0,
            Vector2 warpExitFacing = default,
            int sequenceDoorCount = 0,
            int sequenceTraversedCount = 0,
            int sequenceLockedCount = 0,
            sbyte lastTraversedSequenceStep = -1,
            bool squashActive = false,
            Vector2 squashPosition = default,
            Vector2 squashFacing = default,
            float squashElevationY = 0f,
            float squashHop01 = 0f,
            float squashAnticipation01 = 0f,
            float squashSlamPulse01 = 0f,
            VoidSquashStage squashStage = VoidSquashStage.Stalking,
            float squashStageProgress01 = 0f,
            bool escapeCountdownActive = false,
            float escapeTimeRemaining = 0f,
            float escapeDuration = 0f,
            int madnessStacks = 0,
            int madnessMaxStacks = 0,
            int madnessTier1Threshold = 0,
            int madnessTier2Threshold = 0,
            bool nextbotActive = false,
            VoidNextbotStage nextbotStage = VoidNextbotStage.Stalking,
            Vector2 nextbotPosition = default,
            Vector2 nextbotFacing = default,
            float nextbotElevationY = 0f,
            float nextbotSpeed = 0f,
            float nextbotJumpscareElapsed = 0f)
        {
            Active = active;
            RevealTrail = revealTrail;
            Escaped = escaped;
            Failed = failed;
            ArenaCenter = arenaCenter;
            ArenaRadius = arenaRadius;
            ExitPosition = exitPosition;
            ExitRadius = exitRadius;
            TimeRemaining = timeRemaining;
            Duration = duration;
            FurthestWaypointIndex = furthestWaypointIndex;
            WaypointCount = waypointCount;
            ToggleSlotIndex = toggleSlotIndex;
            PhantomsHitCount = phantomsHitCount;
            ShardsCollectedThisTrial = shardsCollectedThisTrial;
            TotalMemoryShards = totalMemoryShards;
            ShardCount = shardCount;
            KeyCollected = keyCollected;
            KeyPosition = keyPosition;
            KeyElevationY = keyElevationY;
            KeyWaypointIndex = keyWaypointIndex;
            ExitLockedNoticeRemaining = exitLockedNoticeRemaining;
            VisionRadius = visionRadius;
            MaxVisionRadius = maxVisionRadius;
            VisionFraction01 = visionFraction01;
            EyesCooldownRemaining = eyesCooldownRemaining;
            EyesCooldownTotal = eyesCooldownTotal;
            StrashilkaPhase = strashilkaPhase;
            StrashilkaPosition = strashilkaPosition;
            StrashilkaFacing = strashilkaFacing;
            StrashilkaElapsed = strashilkaElapsed;
            StrashilkaStareProgress01 = strashilkaStareProgress01;
            IsCrouching = isCrouching;
            IsSprinting = isSprinting;
            SprintStamina01 = sprintStamina01;
            ExitUnlockProgress01 = exitUnlockProgress01;
            SanctuaryActive = sanctuaryActive;
            SanctuaryPosition = sanctuaryPosition;
            SanctuaryElevationY = sanctuaryElevationY;
            SlammedTrapDoorIndex = slammedTrapDoorIndex;
            SlammedTrapRemaining = slammedTrapRemaining;
            WarpSeq = warpSeq;
            WarpExitFacing = warpExitFacing;
            SequenceDoorCount = sequenceDoorCount;
            SequenceTraversedCount = sequenceTraversedCount;
            SequenceLockedCount = sequenceLockedCount;
            LastTraversedSequenceStep = lastTraversedSequenceStep;
            SquashActive = squashActive;
            SquashPosition = squashPosition;
            SquashFacing = squashFacing;
            SquashElevationY = squashElevationY;
            SquashHop01 = squashHop01;
            SquashAnticipation01 = squashAnticipation01;
            SquashSlamPulse01 = squashSlamPulse01;
            SquashStage = squashStage;
            SquashStageProgress01 = squashStageProgress01;
            EscapeCountdownActive = escapeCountdownActive;
            EscapeTimeRemaining = escapeTimeRemaining;
            EscapeDuration = escapeDuration;
            MadnessStacks = madnessStacks;
            MadnessMaxStacks = madnessMaxStacks;
            MadnessTier1Threshold = madnessTier1Threshold;
            MadnessTier2Threshold = madnessTier2Threshold;
            NextbotActive = nextbotActive;
            NextbotStage = nextbotStage;
            NextbotPosition = nextbotPosition;
            NextbotFacing = nextbotFacing;
            NextbotElevationY = nextbotElevationY;
            NextbotSpeed = nextbotSpeed;
            NextbotJumpscareElapsed = nextbotJumpscareElapsed;
        }
    }

    /// <summary>Hero-agnostic view snapshot of a cursed decoy crimson shard trap inside a Void Mansion.</summary>
    public readonly struct VoidDecoyShardViewState
    {
        public readonly Vector2 Position;
        public readonly float ElevationY;
        public readonly bool Triggered;

        public VoidDecoyShardViewState(Vector2 position, float elevationY, bool triggered)
        {
            Position = position;
            ElevationY = elevationY;
            Triggered = triggered;
        }
    }

    /// <summary>Hero-agnostic view snapshot of a single door in a generated Void Mansion transition sequence.</summary>
    public readonly struct VoidSequenceDoorViewState
    {
        public readonly byte StepIndex;
        public readonly byte DoorIndex;
        public readonly byte DestDoorIndex;
        public readonly sbyte DestExitSign;
        public readonly sbyte RequiredStep;
        public readonly bool Traversed;
        public readonly bool IsUnlocked;
        public readonly byte DestRoomId;

        public VoidSequenceDoorViewState(
            byte stepIndex,
            byte doorIndex,
            byte destDoorIndex,
            sbyte destExitSign,
            sbyte requiredStep,
            bool traversed,
            bool isUnlocked,
            byte destRoomId)
        {
            StepIndex = stepIndex;
            DoorIndex = doorIndex;
            DestDoorIndex = destDoorIndex;
            DestExitSign = destExitSign;
            RequiredStep = requiredStep;
            Traversed = traversed;
            IsUnlocked = isUnlocked;
            DestRoomId = destRoomId;
        }
    }

    /// <summary>Hero-agnostic view snapshot of a solitary walking spectral Nanaya apparition inside a Void Trial.</summary>
    public readonly struct VoidPhantomViewState
    {
        public readonly bool Active;
        public readonly Vector2 Position;
        public readonly Vector2 Facing;
        public readonly float Speed;
        public readonly float AnimPhase;
        public readonly float Age;
        public readonly float Duration;

        public VoidPhantomViewState(
            bool active,
            Vector2 position,
            Vector2 facing,
            float speed,
            float animPhase,
            float age = 0f,
            float duration = 4.0f)
        {
            Active = active;
            Position = position;
            Facing = facing;
            Speed = speed;
            AnimPhase = animPhase;
            Age = age;
            Duration = duration;
        }
    }

    /// <summary>Hero-agnostic view snapshot of a fake doorway illusion placed inside a Void Mansion.</summary>
    public readonly struct VoidFakeDoorViewState
    {
        public readonly Vector2 Position;
        public readonly float ElevationY;
        /// <summary>Unity world Y rotation in degrees where local +Z points inward into the room.</summary>
        public readonly float FacingYawDeg;
        public readonly bool Triggered;

        public VoidFakeDoorViewState(Vector2 position, float elevationY, float facingYawDeg, bool triggered)
        {
            Position = position;
            ElevationY = elevationY;
            FacingYawDeg = facingYawDeg;
            Triggered = triggered;
        }
    }

    /// <summary>Hero-agnostic view snapshot of a collectible memory shard inside a Void Mansion.</summary>
    public readonly struct VoidShardViewState
    {
        public readonly Vector2 Position;
        public readonly float ElevationY;
        public readonly bool Collected;

        public VoidShardViewState(Vector2 position, float elevationY, bool collected)
        {
            Position = position;
            ElevationY = elevationY;
            Collected = collected;
        }
    }

    /// <summary>What objective a guiding benevolent echo clone in a Void Trial is running toward.</summary>
    public enum VoidGuideTargetKind : byte
    {
        Shard = 0,
        Key = 1,
        Exit = 2,
    }

    /// <summary>Hero-agnostic view snapshot of a benevolent guiding Tohno echo clone running toward a Shard, Key, or Exit.</summary>
    public readonly struct VoidGuideEchoViewState
    {
        public readonly bool Active;
        public readonly Vector2 Position;
        public readonly Vector2 Facing;
        public readonly float Speed;
        public readonly float AnimPhase;
        public readonly float Age;
        public readonly float Duration;
        public readonly VoidGuideTargetKind TargetKind;

        public VoidGuideEchoViewState(
            bool active,
            Vector2 position,
            Vector2 facing,
            float speed,
            float animPhase,
            float age,
            float duration,
            VoidGuideTargetKind targetKind)
        {
            Active = active;
            Position = position;
            Facing = facing;
            Speed = speed;
            AnimPhase = animPhase;
            Age = age;
            Duration = duration;
            TargetKind = targetKind;
        }
    }

    /// <summary>Role interface for abilities whose traps/bombs attached to map props react when a carried or launched prop strikes an enemy unit.</summary>
    internal interface IMapPropImpactListener
    {
        void OnMapPropUnitImpact(Simulation sim, Unit owner, int propId, Unit hitTarget, Vector2 impactPos, Vector2 travelDir);
    }

    /// <summary>
    /// Role interface for heroes with a personal Round 8 black-void trial that isolates them in <see cref="MapNavGrid.ZoneMansion"/> / <see cref="MapNavGrid.ZoneVoid"/>
    /// while permitting movement and a specific sight-reveal ability (bypassing Duel pre-fight/combo blocks),
    /// and optionally drives the Round 10 Mansion Event proc chance.
    /// </summary>
    public interface IVoidTrialAbility
    {
        bool IsVoidTrialActive(Unit caster);
        bool AllowsAbilityDuringVoidTrial(Unit caster, Ability ability);
        bool TryGetVoidTrialState(Unit caster, out VoidTrialViewState state);
        int CopyVoidTrailPoints(Unit caster, Span<Vector2> buffer);
        int CopyVoidPhantoms(Unit caster, Span<VoidPhantomViewState> buffer);
        int CopyVoidGuideEchoes(Unit caster, Span<VoidGuideEchoViewState> buffer);
        int CopyVoidFakeDoors(Unit caster, Span<VoidFakeDoorViewState> buffer);
        int CopyVoidShards(Unit caster, Span<VoidShardViewState> buffer);
        int CopyVoidDecoyShards(Unit caster, Span<VoidDecoyShardViewState> buffer) => 0;
        int CopyVoidSequenceDoors(Unit caster, Span<VoidSequenceDoorViewState> buffer) => 0;
        bool TryEnterRound8Event(Simulation sim, Unit caster);
        void OnRound8DuelFinished(Simulation sim, Unit caster, float escapeSeconds) { }
        bool TryGetVoidEscapeRemaining(Unit caster, out float remaining) { remaining = 0f; return false; }
        void ExitVoidTrialImmediate(Simulation sim, Unit caster) { }
        bool TryGetRound10MansionEventChance(Simulation sim, Unit caster, out float chancePercent);
        bool HasMansionFullVision(Unit caster) => false;
        void GetMansionFinaleDurations(out float defeatDuration, out float victoryDuration) { defeatDuration = 9.85f; victoryDuration = 12.05f; }
        void PrepareForForcedMansionEvent(Simulation sim, Unit caster) { }
        void OnMansionEventStarted(Simulation sim, Unit caster, bool isTriggerUnit) { }
        void OnMansionEventEnded(Simulation sim, Unit caster, int mansionOutcome, bool isTriggerUnit, bool restarted = false, bool immediateAwakening = false) { }
    }

    /// <summary>
    /// Role interface for heroes whose paired Master (Command Seals, Master abilities, and passive items)
    /// remains usable during the Round 10 Tohno Mansion Event.
    /// </summary>
    public interface IMansionMasterExemptionAbility
    {
        bool AllowsMasterInMansionEvent(Simulation sim, Unit hero) => true;
    }

    /// <summary>
    /// Role interface for abilities that can shatter an enemy target's active HP barrier on hit
    /// before incoming HP damage resolves (authority only).
    /// </summary>
    public interface IBarrierBreakerAbility
    {
        bool TryBreakTargetBarrier(Simulation sim, Unit owner, Unit hpTarget, Unit source, bool isDamageOverTime, Vector2? attackTravel);
    }

    /// <summary>
    /// Role interface for abilities that intercept and nullify enemy healing/regeneration
    /// (for example, converting attempted heals into deferred wounds while under an active vision effect).
    /// </summary>
    public interface IEnemyHealInterceptorAbility
    {
        bool TryInterceptEnemyHeal(Simulation sim, Unit owner, Unit target, float effectiveAmount);
    }

    /// <summary>Hero-agnostic snapshot of a single sliced-building corridor perceived by its owner.</summary>
    public readonly struct BuildingRiftViewEntry
    {
        public readonly int Id;
        public readonly int BuildingId;
        public readonly byte Style;
        public readonly Vector2 EntryA;
        public readonly Vector2 ExitB;
        public readonly Vector2 CutOrigin;
        public readonly Vector2 CutDir;
        public readonly float HalfWidth;
        public readonly float Duration;
        public readonly float Age;

        public float Remaining => MathF.Max(0f, Duration - Age);

        public BuildingRiftViewEntry(
            int id,
            int buildingId,
            byte style,
            Vector2 entryA,
            Vector2 exitB,
            Vector2 cutOrigin,
            Vector2 cutDir,
            float halfWidth,
            float duration,
            float age)
        {
            Id = id;
            BuildingId = buildingId;
            Style = style;
            EntryA = entryA;
            ExitB = exitB;
            CutOrigin = cutOrigin;
            CutDir = cutDir;
            HalfWidth = halfWidth;
            Duration = duration;
            Age = age;
        }
    }

    /// <summary>Role interface for abilities that reveal and contribute to the shared sliced-building rift pool (Satsujinki Mystic Eyes &amp; Nanatsuyoru).</summary>
    public interface IBuildingRiftAbility
    {
        bool CanPerceiveBuildingRifts(Unit owner);
        bool AreBuildingRiftsVisibleToOwner(Unit owner);
        int CopyBuildingRifts(Unit owner, Span<BuildingRiftViewEntry> buffer);
        int CopyActiveBuildingRifts(Span<BuildingRiftViewEntry> buffer);
    }

    /// <summary>Role interface for hero or Master abilities that maintain an active player-controllable companion unit.</summary>
    public interface IControllableCompanionAbility
    {
        Unit GetControlledCompanion(Simulation sim, Unit owner);
    }
}
