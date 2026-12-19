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

    /// <summary>Role interface for charge-based abilities refreshed by round resets and Zelretch's Sword.</summary>
    public interface IChargeAbility
    {
        float RefillCharges(Unit caster);
    }

    /// <summary>Describes one sandbox/training state preset button exposed by a hero ability in the Полигон drawer.</summary>
    public readonly struct SandboxPresetInfo
    {
        public readonly string Label;
        public readonly string Tooltip;
        public readonly bool IsActive;

        public SandboxPresetInfo(string label, string tooltip, bool isActive = false)
        {
            Label = label;
            Tooltip = tooltip;
            IsActive = isActive;
        }
    }

    /// <summary>Role interface for hero abilities exposing training/sandbox presets (stacks, forms, evolutions) in the Полигон drawer.</summary>
    public interface ISandboxPresetAbility
    {
        string SandboxSectionTitle { get; }
        int GetSandboxPresets(Unit caster, Span<SandboxPresetInfo> presets);
        void ApplySandboxPreset(Simulation sim, Unit caster, int presetIndex);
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
    }

    internal interface ISameTickStunGuardAbility
    {
        bool BlocksSameTickStun(Simulation sim, Unit target, Modifier stun);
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

    /// <summary>Role interface for abilities whose parries/deflections aim the deflected attack at a chosen unit (e.g., an attacker's teammate).</summary>
    internal interface IParryRedirectAbility
    {
        bool TryChooseParryRedirectTarget(Simulation sim, Unit defender, Unit attacker, Vector2 attackPosition, out Unit redirectTarget);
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

    /// <summary>Role interface for persistent spatial barriers (e.g. Bounded Fields) that intercept moving dashes and projectiles at their perimeter before attack hits/clashes resolve.</summary>
    internal interface ISpatialBarrierAbility
    {
        void ResolveSpatialBarrier(Simulation sim, Unit owner);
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

    /// <summary>Role interface for abilities whose surface portals redirect allied projectiles mid-flight.</summary>
    internal interface IProjectilePortalRedirectAbility
    {
        bool TryRedirectAllyProjectile(Simulation sim, Unit owner, Projectile projectile, Vector2 fromPos, Vector2 toPos, out Vector2 exitPos);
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
            int failStackPenalty)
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
        }
    }

    /// <summary>Role interface for abilities that pull the caster into an isolated QTE trial with custom input interception and HUD overlay.</summary>
    public interface IQteTrialAbility
    {
        bool IsQteTrialActive(Unit caster);
        bool TryGetQteTrialState(Unit caster, out QteTrialHudState state);
        bool TryHandleQteInput(Simulation sim, Unit caster, QteKey key);
    }
}
