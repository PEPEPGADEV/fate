# Public API Index

Auto-generated via `Fbt/Docs/Regenerate API Index` (`ApiIndexGenerator.Regenerate`).
Verified against code by `DocsFreshnessTests.ApiIndex_IsUpToDate`.

## Fbt.Core

### Ability
```csharp
internal virtual bool AffectsUnitHeight { get; }
virtual bool AimOnHudClick { get; }
internal virtual bool AllowsDashWhileComboAnchored { get; }
internal virtual bool AllowsMovementDuringCast { get; }
virtual float AreaHint { get; }
virtual int BaseCombatLevel { get; }
internal virtual bool BreaksInvisibilityOnCast { get; }
internal virtual bool BypassesOrderBuffer { get; }
internal virtual bool CanElevateOtherUnits { get; }
virtual bool CanSteerCast { get; }
virtual bool CanUseWhileStunned { get; }
internal virtual bool CancelsOnMoveOrOtherCast { get; }
virtual bool CastCountsUp { get; }
virtual bool CenterRangeOnOwnerHero { get; }
virtual ValueTuple<float, float> ChargeCooldown { get; }
internal virtual bool CollidesKnockbackWithUnits { get; }
virtual DamageKind DamageKind { get; }
virtual float EmpoweredAttackRange { get; }
internal virtual bool HasActiveForm { get; }
virtual bool HasCombatLevel { get; }
internal virtual bool HasSnapshotState { get; }
virtual bool HidesCastBarFromEnemies { get; }
virtual bool IsCombo { get; }
virtual bool IsInstantToggle { get; }
virtual bool IsPassive { get; }
bool IsReady { get; }
internal virtual AbilityMimicKind MimicKind { get; }
protected virtual float MinCastTime { get; }
internal virtual bool NotifiesReactionOnComplete { get; }
internal virtual bool PreservesAirArcOnWallHit { get; }
internal virtual bool PreservesMoveOnCast { get; }
virtual float RangeHint { get; }
virtual bool RequiresUnitTarget { get; }
internal virtual bool SharesOwnerHealth { get; }
virtual bool ShowsToggleBuffInHud { get; }
virtual string TargetMarkLabel { get; }
virtual string TargetMarkStyleClass { get; }
internal virtual bool TicksCooldownWhileDead { get; }
internal virtual bool TicksOrdinaryCooldown { get; }
virtual float UnitCastRange { get; }
virtual bool UsableInBuyPhase { get; }
internal virtual int VisualSnapCount { get; }
protected internal virtual Ability ActiveForm(Simulation sim, Unit caster)
virtual float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
virtual bool AimOnHudClickFor(Unit caster)
internal virtual bool AllowsMovementDuringCastFor(Unit caster)
virtual bool AllowsOptionalUnitTarget(Unit caster)
internal virtual bool AllowsOrderBuffering(Unit caster)
virtual bool AllowsPointTarget(Unit caster)
virtual bool AllowsSelfTarget(Unit caster)
virtual Ability AltSlotAbility(Simulation sim, Unit caster)
virtual float AmbientRangeHintFor(Unit caster)
protected internal virtual void ApplyCompleteCooldown(Simulation sim, Unit caster)
protected internal virtual void ApplyInterruptCooldown(Simulation sim, Unit caster, bool startCooldown, bool beforeCastStart = false)
virtual float AreaHintFor(Unit caster)
internal virtual bool BlocksActions(Unit caster)
internal virtual bool BlocksOrder(Unit caster, Order order)
internal virtual bool BlocksRoundEnd(Unit caster)
internal virtual bool BlocksSameTickCounterHit(Simulation sim, Unit owner)
internal virtual bool BlocksSameTickCounterHit(Simulation sim, Unit owner, Unit attacker)
internal virtual bool BlocksTargetKnockback(Unit owner, Unit target)
internal virtual bool CanAbsorbElectrifiedPropShock(Unit owner)
virtual bool CanBypassCooldown(Unit caster)
virtual bool CanBypassCooldownForSelfCast(Unit caster)
protected internal virtual bool CanCast(Simulation sim, Unit caster)
protected internal virtual bool CanCompleteCast(Simulation sim, Unit caster, CastTarget target)
internal virtual bool CanInterceptCast(Simulation sim, Unit caster)
internal virtual bool CanProjectileHitTarget(Simulation sim, Unit source, Projectile projectile, Unit target)
virtual bool CanSteerActive(Unit caster)
protected internal virtual bool CanTarget(Simulation sim, Unit caster, CastTarget target)
virtual bool CanUseInCurrentState(Simulation sim, Unit caster)
internal virtual void CancelActive(Simulation sim, Unit caster)
internal virtual bool CancelsDashOnCast(Unit caster)
internal virtual bool CancelsDashOnOrder(Unit caster)
virtual bool CancelsOnMoveOrOtherCastFor(Unit caster)
virtual float CastAnimationRateScale(Unit caster)
virtual bool CastCountsUpFor(Unit caster)
virtual float CastDisplayValue(Unit caster)
virtual float CastFraction(Unit caster)
internal virtual float CastRateMultiplier(Unit caster)
virtual float CastTimeFor(Unit caster)
virtual float CastTimeFor(Unit caster, CastTarget target)
virtual Vector2 ClampAreaCenter(Simulation sim, Unit caster, Vector2 point)
internal virtual void ClearInSnowSlot(Simulation sim, Unit caster, int slot)
virtual float ConeAngleHintFor(Unit caster)
virtual float CooldownRemainingFor(Unit caster)
float CooldownRemainingForTarget(Simulation sim, Unit caster, CastTarget target)
virtual DamageKind DamageKindFor(Unit caster)
internal virtual bool DeflectsClashingAttacks(Unit caster, DashState dash)
internal virtual bool DelaysCast(Unit caster, Ability cast)
virtual bool DisablesNightLightsActive(Unit owner)
virtual int EffectiveCombatLevel(Unit caster)
virtual float EffectiveCooldown(Unit caster)
virtual bool ElectrifiesConductivePropsActive(Unit owner)
virtual bool EnablesProceduralMapClutter(Unit caster)
protected internal virtual bool EngagesIgnoringHigherClash(Unit source)
protected internal virtual float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
protected internal virtual float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
internal virtual float EvaluateKnockbackHorizontalProgress(float linearProgress)
protected internal abstract void Execute(Simulation sim, Unit caster, CastTarget target)
internal virtual void FollowAfterDashes(Simulation sim, Unit caster)
internal virtual void ForceEndCombo(Simulation sim, Unit caster)
virtual bool ForcesNightSkyActive(Unit owner)
virtual void GetDisplayedCooldown(Simulation sim, Unit caster, out float remaining, out float total)
internal virtual bool GrantsEnemyFogVisionActive(Unit caster)
internal virtual bool GrantsFreePathingActive(Unit caster)
internal virtual bool GrantsTrueSightInVision(Unit owner)
virtual bool HasCombatLevelFor(Unit caster)
internal virtual bool HasPendingRoundRevive(Unit caster)
virtual bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
virtual bool HidesHud(Unit caster)
virtual bool HidesOtherSlots(Unit caster, int slotAbilityIndex)
internal virtual int HitLevel(Unit caster)
internal virtual bool IgnoresLowerLevelClash(Unit caster, DashState dash)
internal virtual bool IgnoresMoveSpeedSlowsActive(Unit caster)
internal virtual bool IgnoresSharedCompanionHit(Simulation sim, Unit caster)
internal virtual bool IgnoresStunDuringActive(Unit caster)
internal virtual bool IgnoresStunDuringCast(Unit caster)
internal virtual bool IgnoresStunDuringDash(Unit caster, DashState dash)
virtual float InnerRangeHintFor(Unit caster)
virtual float InteractivePropReach(Unit caster)
internal virtual bool IsComboAnchoredActive(Unit caster)
virtual bool IsComboFor(Unit caster)
internal virtual bool IsComboProtectedActive(Unit caster)
virtual bool IsCounterAbility(Unit caster)
virtual bool IsDefensiveAbility(Unit caster)
internal virtual bool IsDirectDashHitFor(DashState dash, int targetId)
internal virtual bool IsDirectOnlyActive(Unit caster)
virtual bool IsExhausted(Simulation sim, Unit caster)
internal virtual bool IsHiddenFromMapActive(Unit caster)
internal virtual bool IsHiddenSlot(Unit caster)
internal virtual bool IsHiddenSlot(Simulation sim, Unit caster)
virtual bool IsLocked(Simulation sim, Unit caster)
virtual bool IsOpen(Simulation sim, Unit caster)
virtual bool IsPassiveFor(Unit caster)
virtual bool IsProjectileHiddenFromEnemies(Simulation sim, Unit source, Projectile projectile, Vector2 position)
virtual bool IsReadyFor(Unit caster)
virtual bool IsReadyFor(Simulation sim, Unit caster)
bool IsReadyForTarget(Simulation sim, Unit caster, CastTarget target)
virtual bool IsToggleOn(Unit caster)
bool IsValidTarget(Simulation sim, Unit caster, CastTarget target)
virtual bool IsolatesEnemyVisionActive(Unit owner, out float visionCap)
long MinRecastTicks(float timeScale, bool wtf = false)
internal virtual float ModifyProjectileSpeedScale(Simulation sim, Unit owner, Projectile projectile)
protected internal virtual bool OnActiveAim(Simulation sim, Unit caster, Vector2 point)
protected internal virtual void OnAttackBlockedByDefense(Simulation sim, Unit caster, Unit defender, float estimatedDamage, bool parried)
protected internal virtual bool OnCastAim(Simulation sim, Unit caster, Vector2 point)
protected internal virtual void OnCastInterrupted(Simulation sim, Unit caster)
protected internal virtual void OnCastStart(Simulation sim, Unit caster)
protected internal virtual void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
protected internal virtual void OnDashHit(Simulation sim, Unit caster, Unit target)
protected internal virtual void OnDashStep(Simulation sim, Unit caster, DashState dash, Vector2 fromPos, Vector2 toPos)
protected internal virtual void OnDefenseBlocked(Simulation sim, Unit caster, Unit attacker, bool parried)
protected internal virtual void OnDefenseBlockedAttack(Simulation sim, Unit caster, Unit attacker, Unit attackerAbilityOwner, Ability attackerAbility, int attackerAbilityIndex, bool parried, bool isProjectile, bool isDash, int attackLevel)
protected internal virtual void OnDefenseBlockedDamage(Simulation sim, Unit caster, float blockedDamage, bool parried)
protected internal virtual void OnDefenseBlockedDamage(Simulation sim, Unit caster, float blockedDamage, bool parried, Unit attacker)
protected internal virtual void OnDefenseEnded(Simulation sim, Unit caster)
protected internal virtual void OnDefenseParried(Simulation sim, Unit caster, Vector2 travel)
protected internal virtual void OnDefensePierced(Simulation sim, Unit caster)
internal virtual void OnElectrifiedPropShock(Simulation sim, Unit owner, int propId, Vector2 propPos)
internal virtual void OnEnemyDispelled(Simulation sim, Unit owner, Unit dispelledTarget, bool strong)
internal virtual void OnEnemyStrongDispelled(Unit dispelledTarget)
protected internal virtual void OnKnockbackPropHit(Simulation sim, Unit caster, Unit knocked, int propId)
protected internal virtual void OnKnockbackUnitHit(Simulation sim, Unit caster, Unit knocked, Unit hitUnit)
protected internal virtual void OnKnockbackWallHit(Simulation sim, Unit caster, Unit target)
internal virtual void OnOwnerCastInterruptedBy(Simulation sim, Unit owner, Unit attacker)
internal virtual void OnOwnerDealtDamage(Simulation sim, Unit owner, Unit target, float damage)
internal virtual void OnOwnerKilled(Simulation sim, Unit caster)
internal virtual bool OnOwnerOrder(Simulation sim, Unit caster, Order order)
internal virtual void OnOwnerOtherCastExecute(Simulation sim, Unit caster, Ability executed)
internal virtual void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other)
internal virtual void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
internal virtual void OnOwnerStunnedBy(Simulation sim, Unit owner, Unit attacker, Modifier stun)
internal virtual void OnOwnerTookDamage(Simulation sim, Unit owner, Unit source, float damage)
internal virtual void OnPreventRevive(Simulation sim, Unit caster)
protected internal virtual void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason)
protected internal virtual void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
protected internal virtual bool OnProjectileLostClash(Simulation sim, Unit source, Projectile losing, Projectile winningProjectile, Unit winningDasher, float contactT)
protected internal virtual bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
protected internal virtual bool OnProjectilePropHit(Simulation sim, Unit source, Projectile projectile, int propId, Vector2 hitPos, Vector2 hitNormal)
protected internal virtual void OnProjectileStep(Simulation sim, Unit source, Projectile projectile, Vector2 fromPos, Vector2 toPos)
protected internal virtual bool OnProjectileTerrainHit(Simulation sim, Unit source, Projectile projectile, Vector2 hitPos, Vector2 hitNormal)
internal virtual void OnRoundEnded(Simulation sim, Unit caster, int winnerTeam)
internal virtual void OnRoundReset(Simulation sim, Unit caster)
internal virtual void OnRoundReturn(Simulation sim, Unit caster)
internal virtual void OnRoundStarted(Simulation sim, Unit caster)
internal virtual void OnUnitDisplaced(Simulation sim, Unit owner, Unit displaced, Ability source)
virtual float OuterAreaHintFor(Unit caster)
protected internal virtual Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
internal virtual bool PausesDefeatTimer(Unit caster)
virtual bool PrefersAllyTarget(Unit caster)
protected internal virtual void PrepareCast(Simulation sim, Unit caster, CastTarget target)
virtual bool PreservesCursorPointOnSelfCast(Unit caster)
internal virtual bool PreservesMoveOnCastFor(Unit caster)
virtual int QueuedOrderCount(Unit caster, int abilityIndex)
virtual float RangeHintFor(Unit caster)
internal virtual void ReadState(BinaryReader r, Simulation sim, Unit caster)
internal virtual float RefreshAbilityCooldown(Unit caster)
internal virtual float RefundBarrierCharge(Unit owner, float amount)
virtual bool RequiresUnitTargetFor(Unit caster)
internal virtual void ResetRoundUsage()
internal virtual float ResetRoundUsageCooldown()
internal virtual void ResetSnapshotState()
protected internal virtual Ability ResolveCastAbility(Simulation sim, Unit caster, CastTarget target)
internal virtual bool RevealsOwnerToEnemiesActive(Unit caster)
internal virtual bool RevealsTargetWithTrueSight(Unit owner, Unit target)
internal virtual bool ShouldStopProjectileOnProp(Simulation sim, Unit source, Projectile projectile, int propId, MapPropKind kind)
virtual bool ShowsDualCooldownSlot(Simulation sim, Unit caster)
virtual string SlotBadgeText(Unit caster)
virtual ValueTuple<int, int> SlotCounter(Unit caster)
virtual bool SnapsToLockedEnemyMaster(Unit caster)
internal virtual void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
internal virtual void StepAlways(Simulation sim, Unit caster)
internal virtual bool StepPostTurn(Simulation sim, Unit caster, float dt)
internal virtual void StepWhileDead(Simulation sim, Unit caster, float dt)
virtual bool SupportsHoldChargeRelease(Unit caster)
internal virtual bool SuppressStartReaction(Unit caster, float castTime)
virtual bool SuppressesDefaultCastClip(Unit caster)
virtual bool TryGetOverheadTimer(Unit caster, out string label, out float remaining, out float duration, out bool ownerOnly)
virtual bool TryGetRangeOrigin(Simulation sim, Unit caster, out Vector2 origin)
virtual bool TryGetResourceBar(Unit caster, out ResourceBarState state)
virtual bool TryGetResourceBar(Unit caster, out ResourceBarState state, bool isOwnerViewer)
virtual bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state)
virtual bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state, bool isOwnerViewer)
protected internal virtual bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
internal virtual bool TryInterceptDamage(Simulation sim, Unit owner, Unit source, float amount)
protected internal virtual bool TryInterceptOrder(Simulation sim, Unit caster, Order order)
internal virtual bool TryModifyVision(Unit owner, float baseRadius, out VisionProfile profile)
internal virtual bool TryPreventLethalDamage(Simulation sim, Unit owner, Unit source, float remainingDamage)
internal virtual bool TryPreventOwnerLethalDamage(Simulation sim, Unit carrier, Unit ownerHero, Unit source, float remainingDamage)
internal virtual bool TryResolveDelegatedAttackAbility(Simulation sim, Unit unit, out Unit ownerHero, out Ability heroAbility)
virtual float UnitCastRangeFor(Unit caster)
virtual float UnitCastRangeFor(Simulation sim, Unit caster, Unit target)
internal virtual float UnitHeight(Simulation sim, Unit owner, Unit unit)
virtual bool UsableInBuyPhaseFor(Unit caster)
internal virtual void ValidateSnapshotState(Unit caster)
internal virtual bool WillInterceptDamage(Simulation sim, Unit owner, Unit source, float expectedDamage = Infinityf)
internal virtual bool WouldThreatenProtectedUnit(Simulation sim, Unit caster, CastTarget target, Unit protectedUnit)
internal virtual void WriteState(BinaryWriter w)
```

### BlackMarketState
```csharp
const float AuctionDuration = 30f
const int BidStep = 250
const int MaxLots = 8
const int PurpleMissBonusPerRound = 15
const int RedMissBonusPerRound = 10
static IReadOnlyList<ValueTuple<ItemId, BlackMarketTier>> DuelDirectCatalog { get; }
static IReadOnlyList<BlackMarketTierInfo> TierDefinitions { get; }
static int DuelDirectPrice(ItemId item)
static bool IsLotItem(ItemId item)
static bool TryGetDuelDirectTier(ItemId item, out BlackMarketTierInfo tierInfo)
IReadOnlyList<BlackMarketLot> Lots { get; }
int EffectiveTierChancePercent(BlackMarketTier tier)
```

### BuildingRiftGeometry
```csharp
const float DefaultRiftDuration = 5f
const float DefaultRiftHalfWidth = 115f
static bool CanAccessBuildingRifts(Unit unit)
static bool CanSliceBuildingDef(Simulation sim, MapBuildingDef building)
static float DistSqPointToSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
static bool IsPointInRifts(IReadOnlyList<BuildingRiftViewEntry> rifts, Vector2 point)
static bool TryBuildRiftBypassPath(Simulation sim, IReadOnlyList<BuildingRiftViewEntry> rifts, Vector2 from, Vector2 goal, List<Vector2> outWaypoints)
static bool TryComputeSlice(Simulation sim, MapBuildingDef building, Vector2 probePoint, Vector2 dir, float halfWidth, out Vector2 entryA, out Vector2 exitB, out Vector2 cutOrigin, out Vector2 cutDir, bool relaxProbeTolerance = false)
static bool TrySlideAlongRifts(IReadOnlyList<BuildingRiftViewEntry> rifts, Vector2 from, Vector2 goal, float budget, out Vector2 next, MapNavGrid nav = null)
```

### BurnModifier
```csharp
const float ChokeHealReductionPct = 25f
const float ChokeMoveSlowPct = 10f
const float TickInterval = 0.5f
static BurnModifier Of(Unit unit)
float IncomingHealingReductionPercent { get; }
float MoveSpeedPercent { get; }
bool CanDispel(bool strong, bool buffs, bool debuffs)
```

### BurnParams
```csharp
readonly float DpsPerStack
readonly float Duration
readonly int MaxStacks
```

### CastRef
```csharp
static CastRef None { get; }
readonly int AbilityIndex
readonly int Tick
readonly int UnitId
bool IsValid { get; }
bool Equals(CastRef other)
```

### ChargePool
```csharp
int Charges
float LastRestoreTotal
float RestoreRemaining
ValueTuple<float, float> ChargeCooldown(int baseMaxCharges)
bool HasNonDefaultState(int baseMaxCharges)
bool IsReady(int maxCharges, float abilityCooldown)
void ReadState(BinaryReader r, int maxAllowedCharges, string label)
float Refill(int maxCharges, int baseMaxCharges, float restoreTotal)
void Reset(int baseMaxCharges, float restoreTotal = 0f)
void RestoreOne(int maxCharges)
ValueTuple<int, int> SlotCounter(int maxCharges)
bool SpendCharge(int maxCharges, float restoreTotal, bool wtf)
bool Step(int maxCharges, int baseMaxCharges, float restoreTotal, float cdDt, bool wtf)
void SyncTalents(int maxCharges, int baseMaxCharges, float restoreTotal, ref float abilityCooldown, int grantBonusCharges)
void WriteState(BinaryWriter w)
```

### ClashInfo
```csharp
readonly int DefenseLevel
readonly int OpponentAbilityIndex
readonly CastRef OpponentCast
readonly int OpponentId
readonly ClashOutcome Outcome
readonly bool ViaDefense
```

### ClashOutcome
```csharp
Won, Tied, Lost
```

### ClientOrderQueue
```csharp
const int MaxDiscrete = 4
int PendingDiscreteCount { get; }
void Clear()
Order DequeueTick()
void Enqueue(Order order, bool continuous = false)
```

### DashEnd
```csharp
Completed, Duration, Hit, Blocked, Collide, Stunned, Interrupted, Parried
```

### DashParams
```csharp
static DashParams Default(float hitRadius)
float AccelerationDuration
float AccelerationStart
bool ClashesAtZeroLevel
float CollisionRadius
float Duration
float ForwardRadius
bool FrontOnly
bool HitPerPathSegment
float HitRadius
bool KeepFacing
int Level
sbyte LevelClampDelta
bool NoUnitHits
bool StopOnHit
DashTerrainMode TerrainMode
```

### DashState
```csharp
IReadOnlyList<int> HitIds { get; }
float HitRadius { get; }
bool IsRouted { get; }
```

### DashTerrainMode
```csharp
Stop, Slide, PassThrough, PassThroughAndSettle
```

### HeroData
```csharp
static Dictionary<string, object> Ability(string name)
static bool HasAbility(string name)
static bool HasHero(string name)
static Dictionary<string, object> Hero(string name)
static void Load(string kvText)
static float Value(string ability, string key)
static float Value(string ability, string key, float def)
```

### ItemCatalog
```csharp
static readonly ItemId[] BaseShopItems
const float BatGuardMicroStunDuration = 0.35f
const float BatGuardRecastLockout = 1f
const float BatGuardVisionDuration = 5f
const string BatKey = "item_bat"
const float BigBobCooldown = 60f
const float BigBobLifetime = 30f
const string BillyRelicKey = "item_billy_relic"
static readonly ItemId[] BlackMarketExclusives
const string BlackMarketGuardKey = "item_black_market_guard"
const string BlinkDaggerKey = "item_blink_dagger"
const string BrunoRelicKey = "item_bruno_relic"
const string ContractKey = "item_contract"
const string CraftBeerKey = "item_craft_beer"
const string DanteClockKey = "item_dante_clock"
const string DoomShroomKey = "item_doom_shroom"
const string DustOfAppearanceKey = "item_dust_of_appearance"
const string FatePigKey = "item_fate_pig"
const string GuardCharmKey = "item_guard_charm"
const string HassanRelicKey = "item_hassan_relic"
const string HeiRelicKey = "item_hei_relic"
const string HitogamiRatKey = "item_hitogami_rat"
const string IkkiRelicKey = "item_ikki_relic"
const float ItemTransferRange = 600f
const string KaleidoscopeKey = "item_kaleidoscope"
const float KawarimiGuardDuration = 3.5f
const float KawarimiGuardMoveSpeedPercent = 30f
const float KawarimiGuardVisionPercent = 30f
const string KawarimiKey = "item_kawarimi"
const string KiraRelicKey = "item_kira_relic"
const string LeiHengRelicKey = "item_lei_heng_relic"
const string LiShuwenRelicKey = "item_li_shuwen_relic"
const int MainSlotCount = 6
const ItemId MaxItemId = ItemId.HassanRelic
const float MegaShadowGuardCooldown = 40f
const float MegaShadowGuardDefenseDuration = 4f
const float MegaStrashilkaSquashPopDuration = 0.3f
const string MetalBatRelicKey = "item_metal_bat_relic"
const float NanatsuyoruCastRange = 360f
const float NanatsuyoruCooldown = 15f
const float NanatsuyoruRiftDuration = 5f
const float NanatsuyoruRiftHalfWidth = 115f
const int NanatsuyoruRiftMaxCount = 2
const int ObserverWardMaxStock = 5
const string OkadaRelicKey = "item_okada_relic"
const string PigBrickKey = "item_pig_brick"
const string PigBrickPointKey = "item_pig_brick_point"
static readonly ItemId[] ProjectionSpecialItems
const string RelicTokenKey = "item_hero_relic"
const string RicardoRelicKey = "item_ricardo_relic"
const string RohanRelicKey = "item_rohan_relic"
const int SentryWardMaxStock = 10
const float SentryWardRestockInterval = 30f
const string SquashKey = "item_squash"
const int StashSlotCount = 6
const string StrashilkaKey = "item_strashilka"
static readonly ItemSynthesisRecipe[] SynthesisRecipes
const string TeterivBeerKey = "item_teteriv_beer"
const float TohsakaGuardDuration = 10f
const float TohsakaGuardHealFraction = 0.25f
const float TohsakaGuardMagicResist = 0.15f
const string TohsakaTokiomiKey = "item_tohsaka_tokiomi"
const int TotalSlotCount = 12
const string ValencinaRelicKey = "item_valencina_relic"
const string VanishStepKey = "item_vanish_step"
const string VespaRelicKey = "item_vespa_relic"
const string WardObserverKey = "item_fate_ward_observer"
const float WardRestockInterval = 60f
const string WardSentryKey = "item_fate_ward_sentry"
const string ZelretchSwordKey = "item_zelretch_sword"
const string ZenitsuRelicKey = "item_zenitsu_relic"
static float BatBehindDistance { get; }
static float BlinkDaggerCooldown { get; }
static float BlinkDaggerInvisDuration { get; }
static float BlinkDaggerRange { get; }
static float ContractAllyDamageMultiplier { get; }
static float ContractCooldown { get; }
static float ContractMirrorDamagePercent { get; }
static float CraftBeerCooldown { get; }
static float CraftBeerRefillFraction { get; }
static float CraftBeerRefillPercent { get; }
static float DanteClockCooldown { get; }
static float DanteClockDuration { get; }
static float DoomShroomCooldown { get; }
static float DoomShroomFuseDuration { get; }
static float DoomShroomInnerDamage { get; }
static float DoomShroomInnerRadius { get; }
static float DoomShroomInnerStun { get; }
static float DoomShroomOuterDamage { get; }
static float DoomShroomOuterRadius { get; }
static float DoomShroomOuterStun { get; }
static float DustCooldown { get; }
static float DustDuration { get; }
static float DustRadius { get; }
static float FatePigChargeTime { get; }
static float FatePigCooldown { get; }
static float FatePigMaxDamage { get; }
static float FatePigMaxRadius { get; }
static float FatePigMaxStun { get; }
static float FatePigSpeed { get; }
static float GuardCharmCooldown { get; }
static float GuardCharmDuration { get; }
static int GuardCharmLevel { get; }
static float HitogamiRatChaseLifetime { get; }
static float HitogamiRatCooldown { get; }
static float HitogamiRatExplosionDamage { get; }
static float HitogamiRatExplosionRadius { get; }
static float HitogamiRatInfestLifetime { get; }
static float HitogamiRatInflateDuration { get; }
static float HitogamiRatLatchRange { get; }
static float HitogamiRatLeapDuration { get; }
static float HitogamiRatMoveSpeed { get; }
static float HitogamiRatPoisonDps { get; }
static float HitogamiRatPoisonDuration { get; }
static float HitogamiRatPoisonTickInterval { get; }
static float HitogamiRatTriggerRadius { get; }
static float IkkiRelicBonusAgility { get; }
static float IkkiRelicDuration { get; }
static float KaleidoscopeCooldown { get; }
static float KaleidoscopeDamageAmpPercent { get; }
static float KaleidoscopeDuration { get; }
static float KawarimiBaseInvisDuration { get; }
static float KawarimiMaxRadius { get; }
static float KawarimiMinRadius { get; }
static byte PigBrickCharges { get; }
static float PigBrickCooldown { get; }
static float PigBrickDamage { get; }
static float PigBrickKnockbackDistance { get; }
static float PigBrickKnockbackDuration { get; }
static float PigBrickLifetime { get; }
static float PigBrickPointDistance { get; }
static float PigBrickRadius { get; }
static float PigBrickSpeed { get; }
static float PigBrickStunDuration { get; }
static float ReactionCharmAccumulatedThreshold { get; }
static float ReactionCharmCooldown { get; }
static float ReactionCharmDuration { get; }
static float ReactionCharmThreshold { get; }
static int RelicCost { get; }
static float SquashCooldown { get; }
static float SquashDamage { get; }
static float SquashDetectionRadius { get; }
static float SquashDirectDamage { get; }
static float SquashDirectRadius { get; }
static float SquashDirectStunDuration { get; }
static float SquashFallDuration { get; }
static float SquashImpactRadius { get; }
static float SquashLifetime { get; }
static float SquashLookDuration { get; }
static float SquashMaxJumpRange { get; }
static float SquashPreLaunchDuration { get; }
static float SquashRiseDuration { get; }
static float SquashSlamHoldDuration { get; }
static float SquashStunDuration { get; }
static float StrashilkaHitDamage { get; }
static float StrashilkaHitStun { get; }
static float StrashilkaMinStunDuration { get; }
static float StrashilkaRadius { get; }
static float StrashilkaRampDuration { get; }
static float StrashilkaStunDuration { get; }
static float StrashilkaThrowDamage { get; }
static float StrashilkaThrowDistance { get; }
static float TeterivBeerCooldown { get; }
static float TeterivBeerDuration { get; }
static float TeterivBeerHealTotal { get; }
static float TohsakaRadius { get; }
static float TohsakaStunDuration { get; }
static float VanishStepBlinkRange { get; }
static float VanishStepCooldown { get; }
static float VanishStepHideDelay { get; }
static float VanishStepHideDuration { get; }
static float WardObserverLifetime { get; }
static float WardSentryLifetime { get; }
static float WardSentryTrueSightRange { get; }
static float ZelretchCooldown { get; }
static float ZelretchEmptyCooldown { get; }
static float ZenitsuRelicMarkChargeGain { get; }
static float AreaHint(ItemId id)
static float BaseCooldown(ItemId id)
static bool BreaksAfterSingleUseWhenProjected(ItemId id)
static float CastRange(ItemId id)
static int CombatLevelOf(ItemId id)
static int Cost(ItemId id)
static bool GrantsTalentCurrencyOnAcquire(ItemId id)
static bool HasShopStock(ItemId id)
static bool HasSynthesisRecipeForIngredient(ItemId id)
static byte InitialCharges(ItemId id)
static ushort InitialChargesFor(ItemId id, bool projected)
static bool IsActive(ItemId id)
static bool IsBaseShopItem(ItemId id)
static bool IsBlackMarketExclusive(ItemId id)
static bool IsBuyableAnywhere(ItemId id)
static bool IsCounterOrDefensiveItem(ItemId id)
static bool IsDroppable(ItemId id)
static bool IsDuelExclusiveItem(ItemId id)
static bool IsImmediate(ItemId id)
static bool IsMegaItem(ItemId id)
static bool IsPepsimanEventCan(ItemId id)
static bool IsProjectionForbidden(ItemId id)
static bool IsRelic(ItemId id)
static bool IsSellable(ItemId id)
static bool IsShareable(ItemId id)
static bool IsStackable(ItemId id)
static int MaxShopStock(ItemId id)
static ushort MaxStackCharges(ItemId id)
static ItemId RelicForHero(string loadout)
static string SharedCooldownGroup(ItemId id)
static ItemTargetKind TargetKindOf(ItemId id)
static bool TryFindSynthesisRecipe(ItemId a, ItemId b, out ItemSynthesisRecipe recipe)
static bool TryGetSynthesisRecipeForResult(ItemId result, out ItemSynthesisRecipe recipe)
static bool UsableInBuyPhase(ItemId id)
```

### Loadouts
```csharp
const string AngraGrail = "angra_grail"
const string BigPepsiCanVehicle = "big_pepsi_can_vehicle"
const string Billy = "billy"
const string BillyHero = "npc_dota_hero_billy_template"
const string Bruno = "bruno"
const string BrunoHero = "npc_dota_hero_bruno_template"
const string BrunoStand = "bruno_stand"
const string ColaVending = "cola_vending"
const string DarkSakura = "dark_sakura"
const string Hassan = "hassan"
const string HassanHero = "npc_dota_hero_hassan_template"
const string Hei = "hei"
const string HeiHero = "npc_dota_hero_hei_template"
const string HeraclesSummon = "heracles_summon"
const string HeroDecoy = "hero_decoy"
const string HitogamiRat = "hitogami_rat"
const string Ikki = "ikki"
const string IkkiHero = "npc_dota_hero_juggernaut_template"
const string Ilyasviel = "ilyasviel"
const string Kira = "kira"
const string KiraHero = "npc_dota_hero_kira_template"
const string KiraStand = "kira_stand"
const string Kiritsugu = "kiritsugu"
const string KnifeTrap = "knife_trap"
const string LeiHeng = "lei_heng"
const string LeiHengHero = "npc_dota_hero_lei_heng_template"
const string Len = "len"
const string LiShuwen = "li_shuwen"
const string LiShuwenHero = "npc_dota_hero_li_shuwen_template"
const string MetalBat = "metal_bat"
const string MetalBatHero = "npc_dota_hero_metal_bat_template"
const string Okada = "okada"
const string OkadaHero = "npc_dota_hero_okada_template"
const string PepsiVending = "pepsi_vending"
const string Pepsiman = "pepsiman"
static readonly IReadOnlyList<string> PlayableHeroes
static readonly IReadOnlyList<string> PlayableMasters
const string Proto = "proto"
const string Ricardo = "ricardo"
const string RicardoHero = "npc_dota_hero_ricardo"
const string Rin = "rin"
const string Rohan = "rohan"
const string RohanHero = "npc_dota_hero_rohan"
const string RohanStand = "rohan_stand"
const string RyougiShiki = "ryougi_shiki"
const string RyougiShikiHero = "npc_dota_hero_ryougi_shiki_template"
static readonly IReadOnlyList<string> SandboxHeroes
const string SheerHeartAttack = "sheer_heart_attack"
const string Shiro = "shiro"
const string Squash = "squash"
const string StrashilkaHunter = "strashilka_hunter"
const string StrashilkaMine = "strashilka_mine"
const string TohnoShiki = "tohno_shiki"
const string TohnoShikiHero = "npc_dota_hero_tohno_shiki_template"
const string Valencina = "valencina"
const string ValencinaHero = "npc_dota_hero_valencina_template"
const string Vespa = "vespa"
const string VespaHero = "npc_dota_hero_vespa_template"
const string WardObserver = "ward_observer"
const string WardSentry = "ward_sentry"
const string Zenitsu = "zenitsu"
const string ZenitsuHero = "npc_dota_hero_zuus_template"
static float HeadHeight(string loadout)
static void HeadOffset(Simulation sim, Unit unit, out float forwardOffset, out float headHeight)
static string HeroKey(string loadout)
static bool IsKnownLoadout(string loadout)
static bool IsMaster(string loadout)
static bool IsSandboxOnly(string loadout)
static IReadOnlyList<int> Slots(string loadout)
```

### MangModifier
```csharp
static MangModifier Of(Unit unit)
float AgilityBonus { get; }
bool CombatLevelAppliesToItems { get; }
int CombatLevelBonus { get; }
int DefenseLevelBonus { get; }
bool InfiniteDuration { get; }
bool CanDispel(bool strong, bool buffs, bool debuffs)
```

### MapNavGrid
```csharp
const float CliffSightHeight = 118f
static readonly Vector2 DuelArenaCenter
static readonly Vector2[] DuelArenaPillarCenters
const float DuelArenaPillarRadius = 112f
const float DuelArenaWalkRadius = 2688f
const float DuelArenaWalkRadiusX = 3968f
const float DuelArenaWalkRadiusY = 2688f
static readonly Vector2 DuelLobby0Center
static readonly Vector2 DuelLobby0MerchantCenter
static readonly Vector2 DuelLobby0SealCenter
static readonly Vector2 DuelLobby0VoidMirrorCenter
static readonly Vector2 DuelLobby1Center
static readonly Vector2 DuelLobby1MerchantCenter
static readonly Vector2 DuelLobby1SealCenter
static readonly Vector2 DuelLobby1VoidMirrorCenter
const float DuelLobbyHalfSize = 960f
const float DuelMerchantStallFrontOffset = 96f
const float DuelMerchantStallHalfWidth = 256f
const float DuelVoidMirrorStandOffset = 175f
const float DuelZoneGroundHeight = 256f
const int HeaderSize = 40
const float MansionArchNorthY = -768f
const float MansionArchSouthY = -1408f
const float MansionBalconyInnerX = 1280f
const float MansionBalconyOuterX = 1600f
const float MansionBalconySouthY = -576f
const float MansionBayNorthY = 896f
static readonly Vector2 MansionCenter
static readonly ValueTuple<byte, byte>[] MansionDoorSideRooms
static readonly MansionDoorDef[] MansionDoors
const float MansionFoyerHalfW = 1216f
const float MansionFoyerSouthY = -2112f
const float MansionGardenHalfW = 1856f
const float MansionGardenStairNorthY = 2880f
const float MansionGardenStairSouthY = 2112f
const float MansionGardenTerraceOuterX = 2432f
const float MansionGroundHeight = 256f
const float MansionHalfDepth = 3968f
const float MansionHalfWidth = 5760f
const float MansionInnerHalfD = 3904f
const float MansionInnerHalfW = 5696f
const float MansionMainStairHalfW = 320f
const float MansionMainStairNorthY = 960f
const float MansionMainStairRailOuterX = 384f
const float MansionMainStairSouthY = 192f
const float MansionMidSplitX = 3904f
const float MansionNorthLandingTopY = 1600f
const float MansionNorthWingWallY = 832f
const int MansionRoomCount = 19
static readonly string[] MansionRoomNames
const float MansionSouthWingWallY = -1664f
const float MansionTatamiWallX = 3648f
const float MansionUpperHeight = 576f
const float MansionUpperSuiteWallY = 1664f
const float MansionWingInnerX = 1664f
const float MansionWingStairBotX = 3200f
const float MansionWingStairNorthY = 1472f
const float MansionWingStairSouthY = 1024f
const float MansionWingStairTopX = 2432f
const int MaxMoveWaypoints = 64
const int MaxProps = 512
const int MaxSnowArenaSlots = 6
const float MaxStepHeight = 48f
const byte MaxZoneId = 9
const byte NavDashPassable = 8
const byte NavRoad = 16
const byte NavSightBlocked = 4
const byte NavTree = 2
const byte NavWalkable = 1
const float PropSpatialCellSize = 512f
const int SmallObstacleMaxCells = 8
const int SmallObstacleMaxSpan = 4
static readonly Vector2 SnowArenaCenter
const float SnowArenaGroundHeight = 256f
const float SnowArenaRegionHalfExtent = 2304f
const float SnowArenaSlotSpacing = 8192f
const float SnowArenaWalkRadius = 1536f
static readonly Vector2 VoidArenaCenter
const float VoidArenaGroundHeight = 256f
const float VoidArenaWalkRadius = 1536f
const byte ZoneAotk = 2
const byte ZoneArena = 1
const byte ZoneDuel = 5
const byte ZoneDuelLobby0 = 6
const byte ZoneDuelLobby1 = 7
const byte ZoneMansion = 9
const byte ZoneOutside = 0
const byte ZoneSnow = 4
const byte ZoneUbw = 3
const byte ZoneVoid = 8
static Vector2 MansionFoyerSpawn { get; }
static MapNavGrid BuildMansionSubGrid()
static MapNavGrid Create(int width, int height, float cell, float originX, float originY, int heightWidth, int heightHeight, float heightCell, byte[] flags, byte[] zones, float[] heights)
static Vector2 DuelLobbyCenter(int team)
static Vector2 DuelLobbyMerchantCenter(int team)
static Vector2 DuelLobbySealCenter(int team)
static Vector2 DuelLobbyVoidMirrorCenter(int team)
static Vector2 DuelLobbyVoidMirrorForward(int team)
static Vector2 DuelLobbyVoidMirrorStandCenter(int team)
static byte DuelLobbyZone(int team)
static string GetMansionDoorLabel(int doorIndex)
static byte GetMansionDoorSideRoom(int doorIndex, sbyte exitSign)
static string GetMansionRoomName(int roomId)
static bool IsDuelZone(byte zoneId)
static bool IsInsideAnyMansionDoorPublic(float lx, float ly)
static bool IsInsideDuelArena(float x, float y, float pad = 0f)
static bool IsInsideDuelArenaPillar(float x, float y, float extraPad = 0f)
static bool IsInsideDuelMerchantStall(int team, float x, float y)
static bool IsInsideMansionBounds(float x, float y, float pad = 0f)
static Vector2 MansionTeamSpawn(int team)
static float SampleMansionHeight(float x, float y)
static Vector2 SnowArenaCenterOf(int slot)
static int SnowArenaSlotOf(float x, float y)
static float SnowSlotOffsetX(int slot)
static bool TryGetShiftedSnowOffsetX(float x, float y, out float offsetX)
static bool TrySampleMansionNavCell(float x, float y, out byte cellFlags)
int BuildingCount { get; }
ReadOnlySpan<MapBuildingDef> Buildings { get; }
ReadOnlySpan<byte> Flags { get; }
bool HasSnowZone { get; }
ReadOnlySpan<float> Heights { get; }
MapNavGrid MansionSubGrid { get; }
int PropCount { get; }
int PropGridCols { get; }
ReadOnlySpan<int> PropGridIndices { get; }
int PropGridRows { get; }
ReadOnlySpan<MapPropDef> Props { get; }
float WallMargin { get; }
ReadOnlySpan<byte> Zones { get; }
bool CanStepCells(int fromCol, int fromRow, int toCol, int toRow)
bool CanTraverseJump(Vector2 from, Vector2 to, float feetHeight, byte zone)
Vector2 CellCenter(int col, int row)
float CellCenterHeight(int col, int row)
int CellIndex(float x, float y)
void CellOf(float x, float y, out int col, out int row)
Vector2 ClampBlink(Vector2 from, Vector2 desired)
Vector2 ClampPointInCell(int col, int row, Vector2 pos)
ushort ComponentId(float x, float y)
MapBuildingDef GetBuilding(int id)
int GetBuildingIdAtCell(int col, int row)
int GetDynamicSightStamp()
float GroundHeight(float x, float y)
bool HasLineOfSight(Vector2 from, Vector2 to, uint blockedDoorMask = 0)
bool HasSightBlocker(float x, float y)
bool HasTree(float x, float y)
bool IsBlocked(float x, float y)
bool IsCellDashTraversable(int col, int row)
bool IsCellTraversable(int col, int row)
bool IsDashTraversable(float x, float y)
bool IsDashTraversablePoint(float x, float y)
bool IsExterior(float x, float y, byte zone)
bool IsRoadPoint(float x, float y)
bool IsSolidWallAt(float x, float y)
bool IsTraversable(float x, float y)
bool IsTraversableInZone(float x, float y, byte requiredZone)
bool IsWalkablePoint(float x, float y)
bool LineFree(Vector2 from, Vector2 to)
Vector2 NearestFree(Vector2 pos, byte requiredZone = 0, ushort requiredComponent = 0)
Vector2 NearestFreeInComponent(Vector2 pos, ushort requiredComponent, byte fallbackZone = 0)
void PrewarmDynamicOverlay(int count = 1)
void PropGridCellRange(int col, int row, out int start, out int end)
MapNavGrid.PropIndexEnumerator QueryPropsInBounds(float minX, float minY, float maxX, float maxY)
MapNavGrid.PropIndexEnumerator QueryPropsInRadius(Vector2 center, float radius)
MapNavGrid RentDynamicOverlay()
Vector2 ResolveMoveGoal(Vector2 start, Vector2 desired, ushort requiredComponent, byte zone, out bool isExterior)
void ReturnDynamicOverlay(MapNavGrid overlay)
JumpSurfaceSample SampleJumpSupportAt(Vector2 point, float feetHeight, float stepUp, byte zone, ushort allowedComponent)
void SetJumpObstacleTops(float[] tops)
void SetProps(MapPropDef[] propDefs)
Vector2 SettleDashPosition(Vector2 pos, Vector2 fallbackFrom, byte requiredZone = 0, ushort requiredComponent = 0)
void StampCircleMask(Vector2 center, float radius, byte[] mask, float featherUnits = 96f)
void StampCircleMaskLocal(Vector2 center, float radius, byte[] localMask, int c0, int r0, int bw, int bh, float featherUnits = 96f)
void StampSightMask(Vector2 viewerPos, float radius, byte[] mask, float featherUnits = 96f, uint blockedDoorMask = 0)
void StampSightMask(Vector2 viewerPos, in VisionProfile vision, byte[] mask, float featherUnits = 96f, uint blockedDoorMask = 0)
void StampSightMaskLocal(Vector2 viewerPos, in VisionProfile vision, byte[] localMask, int c0, int r0, int bw, int bh, float featherUnits = 96f, uint blockedDoorMask = 0)
bool TraceDashSegment(Vector2 from, Vector2 to, out Vector2 lastFree)
bool TraceDashSegmentWithNormal(Vector2 from, Vector2 to, out Vector2 lastFree, out Vector2 hitNormal)
bool TraceSegment(Vector2 from, Vector2 to, out Vector2 lastFree)
bool TryDepenetrateJumpPoint(Vector2 point, float feetHeight, float stepUp, byte zone, ushort allowedComponent, out Vector2 resolved)
bool TryFindBuildingAtOrNear(Vector2 simPoint, float maxDist, out MapBuildingDef building)
bool TryGetPropCellBounds(Vector2 center, float radius, out int c0, out int r0, out int c1, out int r1)
bool TryGetPropCellBounds(float minX, float minY, float maxX, float maxY, out int c0, out int r0, out int c1, out int r1)
bool TryGetZoneWalkBounds(byte zoneId, out Vector2 min, out Vector2 max)
bool TryLoadBytes(ReadOnlySpan<byte> data, out string error)
bool TrySampleJumpPoint(Vector2 point, float feetHeight, float stepUp, byte zone, ushort allowedComponent, out JumpSurfaceSample support)
bool TryTraceJumpSegment(Vector2 from, Vector2 to, float feetHeight, float stepUp, byte zone, ushort allowedComponent, out JumpSurfaceSample endSupport)
void WriteBytes(BinaryWriter writer)
byte ZoneId(float x, float y)
```

### Modifier
```csharp
virtual bool AffectsDamageOverTime { get; }
virtual float AgilityBonus { get; }
virtual float AllStatsPercent { get; }
internal virtual bool AllowsDeadAllyCompanionControl { get; }
virtual bool Anchors { get; }
virtual float BarrierAmount { get; }
virtual float BarrierMaxAmount { get; }
virtual float BaseShopDiscountPercent { get; }
virtual bool BlocksActions { get; }
virtual bool BlocksComboAbilities { get; }
virtual bool CanLowerLevelToZero { get; }
virtual float CastSpeedPercent { get; }
virtual int CasterVsParentLevelBonus { get; }
virtual float ChromaticScreenWeight { get; }
virtual bool CombatLevelAppliesToItems { get; }
virtual int CombatLevelBonus { get; }
virtual int CombatLevelBonusCap { get; }
virtual int CompanionControllerHeroId { get; }
virtual float CooldownPercent { get; }
virtual float CooldownTickRateMultiplier { get; }
virtual float DashSpeedPercent { get; }
virtual int DefenseLevelBonus { get; }
virtual int DefenseLevelBonusCap { get; }
virtual float DeferredDamageAmount { get; }
virtual float DelusionDecayLeadTime { get; }
virtual float DelusionDecayRemaining { get; }
virtual byte DelusionSessionId { get; }
virtual bool DisablesHealing { get; }
virtual bool DisablesPassives { get; }
virtual bool DisablesTeleport { get; }
virtual bool Disarms { get; }
virtual int DrivenVehicleUnitId { get; }
virtual bool FakesDeathToEnemies { get; }
virtual bool GrantsCamouflage { get; }
virtual bool GrantsCamouflageDirectOnly { get; }
virtual bool GrantsComboProtection { get; }
virtual bool GrantsFreePathing { get; }
virtual bool GrantsLocalDelusionIllusion { get; }
virtual bool GrantsProtection { get; }
virtual bool GrantsUncancelableInvisibility { get; }
virtual int HardCombatLevelCap { get; }
virtual bool HidesFromMap { get; }
virtual bool IgnoresGroundObjectTriggers { get; }
virtual bool IgnoresMoveSpeedSlows { get; }
virtual bool IgnoresTrueSight { get; }
virtual float IncomingDamageAmpPercent { get; }
virtual float IncomingDamageReductionPercent { get; }
virtual float IncomingHealingReductionPercent { get; }
virtual bool InfiniteDuration { get; }
virtual float IntelligenceBonus { get; }
virtual bool IsCorruptedHero { get; }
virtual bool IsolatesOwnerVision { get; }
virtual float MagicResistanceBonus { get; }
virtual float MaxHostileUnitTargetRange { get; }
virtual float MoveSpeedAbsolute { get; }
virtual float MoveSpeedBonus { get; }
virtual float MoveSpeedCap { get; }
virtual float MoveSpeedHardCap { get; }
virtual float MoveSpeedPercent { get; }
virtual bool OutgoingDamageAppliesToItems { get; }
virtual float OutgoingDamageFactor { get; }
virtual float OutgoingDamagePercent { get; }
virtual int OutgoingHostileTeam { get; }
virtual float PoisonedHealthAmount { get; }
virtual int PossessorHeroId { get; }
virtual bool PreventsLethalDamage { get; }
virtual bool PreventsMasterReturn { get; }
internal virtual bool RemovedOnCasterLoadoutChange { get; }
internal virtual bool RemovedOnDealDamage { get; }
virtual bool RemovedOnMasterReturn { get; }
virtual float ResourceGainPercent { get; }
virtual bool RevokesMasterAbilities { get; }
virtual bool Roots { get; }
virtual bool Silences { get; }
virtual float StrengthBonus { get; }
virtual bool Stuns { get; }
virtual bool SurvivesDeath { get; }
virtual bool SurvivesRoundReset { get; }
virtual float TrueSightAuraRadius { get; }
virtual float TurnRatePercent { get; }
virtual float UnitTimeScaleFactor { get; }
virtual float VerticalOffset { get; }
virtual float VisionRadiusBonus { get; }
virtual float VisionRadiusCap { get; }
virtual float VisionRadiusPercent { get; }
internal virtual float AbsorbBarrier(float amount)
internal virtual float AbsorbBarrier(Simulation sim, float amount, Unit target, Unit source, bool isDamageOverTime, Vector2? attackTravel)
internal virtual float AbsorbIncomingHeal(Simulation sim, Unit target, float amount)
internal virtual float BarrierAmountFor(Unit target, Unit source, bool isDamageOverTime, Vector2? attackTravel)
virtual bool BlocksAbilityCast(Simulation sim, Unit parent, Ability ability, CastTarget target)
virtual bool BlocksItemUse(ItemId id)
internal virtual bool BlocksParentOrder(Unit parent, Order order)
virtual bool CanDispel(bool strong, bool buffs, bool debuffs)
virtual bool CanSteerParentActive(Unit parent)
virtual string CastBlockReason(Simulation sim, Unit parent, Ability ability, CastTarget target)
internal virtual int DamageRecapAbilityIndex(Unit caster)
virtual float DisabledSlotRemaining(Unit parent, int abilityIndex, Ability activeAbility)
virtual bool DisablesAbilitySlot(Unit parent, int abilityIndex, Ability activeAbility)
virtual float IncomingDamageFactorFrom(Unit source, Unit sourceHero)
virtual bool InterceptsDirectSlotCast(Unit parent, int slotIndex)
internal virtual void OnDispelled(Simulation sim, Unit target)
internal virtual void OnDisplaced(Simulation sim, Unit target)
internal virtual void OnParentAbilityExecuted(Simulation sim, Unit parent, Ability ability)
internal virtual bool OnParentAim(Simulation sim, Unit parent, Vector2 point)
internal virtual void OnParentDealtHeroDamage(Simulation sim, Unit parent, Unit victimHero, float dealtDamage)
internal virtual void OnParentDefenseBlocked(Simulation sim, Unit target, Unit attacker, bool parried)
internal virtual bool OnParentOrder(Simulation sim, Unit parent, Order order)
internal virtual void OnParentSkillCast(Simulation sim, Unit parent)
internal virtual void OnParentTookDamage(Simulation sim, Unit parent, Unit source, float dealtDamage)
virtual float OutgoingDamageFactorAgainst(Unit target)
virtual bool PreventsHarmingUnit(Simulation sim, Unit parent, Unit target)
internal virtual void Read(BinaryReader r)
internal virtual float RefundBarrier(float amount)
internal virtual bool RemovedOnDamage(Unit source, float dealtDamage)
internal virtual bool RemovedOnDisplace(Ability source)
virtual bool RevealsParentThroughFogToTeam(int viewerTeam)
virtual bool RevealsParentWithTrueSightToTeam(int viewerTeam)
internal virtual bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
internal virtual void StepPostCooldown(Simulation sim, Unit unit)
virtual bool TryGetChromaticDrain(out int cutCount, out int hueMask, out float severFlash)
virtual bool TryGetOverheadBadge(out string prefix, out int count, out int max)
virtual bool TryGetPersonalTargetVisionMultiplier(Unit target, out float visionMultiplier)
virtual bool TryGetSource(out ModifierSourceKind kind, out short index)
internal virtual bool TryInterceptParentOrder(Simulation sim, Unit parent, Order order)
internal virtual void Write(BinaryWriter w)
```

### NavPathfinder
```csharp
static Vector2 SampleGuideDirection(MapNavGrid grid, Vector2 currentPos, Vector2 goalPos, IReadOnlyList<Vector2> path)
bool FindPath(MapNavGrid grid, Vector2 startPos, Vector2 goalPos, List<Vector2> outFollowingWaypoints, out Vector2 firstTarget)
bool TryComputeGuidePath(MapNavGrid grid, Vector2 startPos, Vector2 goalPos, List<Vector2> outPath)
void Warmup(MapNavGrid nav)
```

### Order
```csharp
const int InteractAllyAbilityIndex = -2
static Order None { get; }
static Order Aim(Vector2 point, int targetUnitId = -1)
static Order AttackMove(Vector2 point)
static Order AttackUnit(int unitId, Vector2 point, bool fromAttackCommand = false)
static Order Cast(int abilityIndex, Vector2 point)
static Order CastLine(int abilityIndex, Vector2 point, float angle)
static Order CastOn(int abilityIndex, int unitId, Vector2 point)
static Order CastUnitVector(int abilityIndex, int targetUnitId, Vector2 point, float angle)
static Order CastVector(int abilityIndex, Vector2 point, float angle)
static Order DrawStroke(Vector2 point, int op)
static Order Interact(Vector2 point, int abilityIndex = -1)
static Order Move(Vector2 point)
static Order MoveDirection(Vector2 direction)
static Order MoveFacing(Vector2 point, float yawRad, bool jump = false, bool crouch = false, bool sprint = false)
static Order QteInput(QteKey key)
static Order ReleaseCast(int abilityIndex, Vector2 point)
static Order RemoveZone(Vector2 point)
static Order StandFacing(float yawRad, bool jump = false, bool crouch = false)
static Order Stop()
static Order TriadCamera(Vector2 focusPoint, int zoomPercent, bool lockedOnHero)
static Order UseItem(int slot, Vector2 point = default, int targetUnitId = -1)
static Order WeaponSwitch(int mode = 0)
readonly int AbilityIndex
readonly float Angle
readonly bool ForCompanion
readonly bool ForMaster
readonly bool IsVector
readonly OrderKind Kind
readonly bool NoCancel
readonly Vector2 Point
readonly int TargetUnitId
Order WithCompanion(bool forCompanion = true)
Order WithMaster(bool forMaster = true)
Order WithNoCancel(bool noCancel = true)
```

### RhythmScaleState
```csharp
static Ability StrikingOnBeat(Unit unit)
static bool TryFind(Unit unit, out RhythmScaleState state, out bool running, float subTicks = 0f)
static bool TryGet(Unit unit, out RhythmScaleState state, float subTicks = 0f)
static bool TryMatchPress(Unit unit, Ability pressed, float subTicks, out RhythmScaleState state, out Ability matchedSlot, out bool inZone)
readonly bool InSecond
readonly bool InZone
readonly float Length
readonly bool Loaded
readonly float Position
readonly float RatePerTick
readonly bool Reversed
readonly int Rounds
readonly float SecondEnd
readonly Ability SecondSlot
readonly float SecondStart
readonly Ability Slot
readonly int Streak
readonly float ZoneEnd
readonly float ZoneStart
bool HasSecond { get; }
RhythmScaleState Advance(float subTicks, out bool running)
RhythmScaleState AsOneZone()
RhythmScaleState WithSecond(Ability slot, Ability secondSlot, float start, float end, bool inSecond)
```

### RoundState
```csharp
const float BaseShopRadius = 900f
const int BoonEmpoweredSeals = 2
const int BoonMasterUpgrade = 3
const int BoonStats = 1
const float DefaultBuyTime = 5f
const float DefaultZoneActivationDelay = 25f
const float DefaultZoneRadius = 1400f
const float DefeatConfirmDuration = 7f
const int GrailBoonCount = 3
const int GrailGrantRound = 6
const float GrailStatBonus = 10f
const int MasterRefreshSealsCost = 5000
const int MasterSealShopCost = 3000
const float MaxOvertimeSeconds = 3600f
const int MaxPendingContracts = 16
const float OvertimeDamageRampPerSecond = 0.05f
const float OvertimeEntryBufferDuration = 3f
const float OvertimeGraceDuration = 3.5f
const float OvertimeGraceTaperDelay = 20f
const float OvertimeGraceTaperDuration = 20f
const float OvertimeMaxShrinkFraction = 0.75f
const float OvertimeMinGraceDuration = 1.75f
const float OvertimeShrinkDelay = 10f
const float OvertimeShrinkRatePerSecond = 0.05f
const float RemoteShopPriceMultiplier = 1.5f
const float RoundDuration = 120f
const int RoundGold = 2500
const float RoundStartMoveSpeedBonus = 300f
const float RoundStartMoveSpeedDuration = 15f
const int RoundWinGold = 1000
const int RoundWinTarget = 12
const float SellGraceDuration = 10f
const float ZoneCaptureTime = 20f
const int ZoneColumnCount = 5
const float ZoneMaxHeight = 500f
const float ZoneRadiusScalePerExtraPlayer = 0.15f
const int ZoneRowCount = 3
const int ZoneShiftSmallThreshold = 3
const int ZoneSlotCount = 15
static int ColumnForScoreDiff(int team0Score, int team1Score)
static float ComputeZoneRadiusForTeamSize(int maxTeamHeroes)
static int ZoneSlotIndex(int column, int row)
bool HasNoBuyPhase { get; }
bool InBuyPhase { get; }
bool IsCaptureZoneActive { get; }
bool IsOvertimeGraceBurning { get; }
bool MatchEnded { get; }
int OvertimeDamageBonusPercent { get; }
float OvertimeDamageMultiplier { get; }
float OvertimeGraceFraction { get; }
float OvertimeMaxGraceDuration { get; }
float OvertimeZoneScale { get; }
IReadOnlyList<PendingContract> PendingContracts { get; }
float ZoneRadius { get; }
ReadOnlySpan<Vector2> ZoneSlots { get; }
int GetShopStock(int team, ItemId id)
int GetShopStock(int team, ItemId id, out int maxStock, out float restockRemaining)
Vector2 GetZoneSlot(int column, int row)
void ResetWardStock()
int ScoreOf(int team)
Vector2 SpawnOf(int team)
bool TryGetActiveDefeatCountdown(out int team, out float remaining)
float ZoneProgressOf(int team)
```

### SimEvent
```csharp
readonly int AbilityIndex
readonly DashEnd DashEnd
readonly uint Id
readonly SimEventKind Kind
readonly Vector2 Position
readonly int SecondaryId
readonly long Tick
readonly int UnitId
```

### SimEventKind
```csharp
CastStart, CastExecute, DashEnd, Parry, Blink, DefenseBlocked, DefenseParried, DefensePierced, ItemUse, RelicAcquired, ItemEffect, HeroKilled, CastCancel, AttackClash, DashHit, AbilityCue, FakeHeroKilled, PropShocked, ItemBroken, GoldTransferred, ItemTransferred, ItemCombined, DuelCue, PepsimanCue, MansionCue, AngraCue
```

### Simulation
```csharp
const bool AllowSoloSecretShowcase = true
const float AssistWindowSeconds = 15f
const int BleedDamageCode = -20
const float DefaultArenaHalfSize = 1500f
const int ElectrifiedPropDamageCode = -10000
const float Epsilon = 0f
const int EventRetentionTicks = 30
const byte HeaderDeathRecap = 4
const byte HeaderHistory = 2
const byte HeaderInterpTrailer = 8
const byte HeaderWtf = 1
const float HeroAttackAcquireRange = 400f
const float HeroAttackInterval = 1.5f
const float HeroAttackPoint = 0.35f
const float HeroVisionRange = 1800f
const int HistoryLength = 14
const float HullRadius = 24f
const float ItemCastTurnToleranceCos = 0.98f
const float MasterVisionRange = 1200f
const int MaxEvents = 64
const int MaxHeroGold = 10000000
const int MaxPinnedWorldRewindCheckpoints = 8
const int MaxPressLag = 36
const int MaxRewindTicks = 12
const int MaxTemporaryDynamicProps = 96
const float ObserverWardVisionRange = 1600f
const int SharedDebuffTagBleed = 3
const int SharedDebuffTagBurn = 2
const int SharedDebuffTagMark = 4
const int SharedDebuffTagTremor = 1
const float TickDt = 0.017f
const int TickRate = 60
const byte TrailerPauseBriefing = 2
const byte TrailerPausePaused = 1
const byte TrailerProjPortal = 1
const byte TrailerProjStepEnd = 2
const byte TrailerUnitAlive = 1
const byte TrailerUnitBlink = 4
const byte TrailerUnitHeight = 2
const byte TrailerUnitPos = 32
const byte TrailerUnitSnap = 16
const byte TrailerUnitTeleport = 8
const float WardAttackInterval = 1.5f
const float WardAttackRange = 200f
static float BasicAttackRate(Unit unit)
static int BoostCombatLevel(Unit caster, int level)
static int BoostCombatLevel(Unit caster, int level, out int clampDelta)
static int BoostDefenseLevel(Unit caster, int level)
static int BoostItemCombatLevel(Unit caster, int level)
static int BoostItemDefenseLevel(Unit caster, int level)
internal static int BoostLevelAgainst(Unit actor, Unit opponent, int level, int clampDelta = 0, int minLevel = 1, bool isItem = false)
static int BoostWeakCombatLevel(Unit caster, int level)
static int BoostWeakCombatLevel(Unit caster, int level, out int clampDelta)
internal static bool CanAct(Unit unit)
internal static bool CanActForCast(Unit unit)
internal static bool CanBufferOrder(Unit unit, bool throughControl = false)
internal static bool CanCancelDashOnCast(Unit unit)
static bool CanCastThroughControl(Unit unit, Ability ability)
internal static bool CanGrabEnemy(Simulation sim, Unit caster, Unit target, int combatLevel, int clampDelta = 0, bool maintainingLeash = false)
internal static bool CanMoveOrInteract(Unit unit)
static bool CanUnitAct(Unit unit)
internal static Vector2 ClampPointInRange(Vector2 origin, Vector2 target, Vector2 fallbackDir, float maxRange)
internal static Vector2 ClampToDuelLobbyBox(int team, Vector2 point)
static int ClampUnitLevelCap(Unit unit, int level)
internal static Vector2 ClosestPointOnSegment(Vector2 a, Vector2 b, Vector2 p, out float t)
internal static float? ContactDistance(DashParams p, Vector2 from, Vector2 to, Vector2 target, Vector2? fallbackForward = null, float targetHullRadius = 24f)
internal static float? ContactTime(Vector2 aFrom, Vector2 aTo, Vector2 bFrom, Vector2 bTo, float radius)
internal static Vector2 DashPositionAt(Unit unit, float t, out int segmentIndex)
static Vector2 DeflectNormal(Vector2 direction, Vector2 offset, bool leftWhenCentred)
static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
internal static int EffectiveProjectileLevel(Projectile p, Unit attacker, Unit opponent)
static void Face(Unit unit, Vector2 direction, bool instant)
static float FirstPersonSecondaryCooldown(Unit unit)
internal static bool HasBlockingDefense(Unit target, Unit attacker, int attackLevel, Vector2 travel, bool isProjectile = false, bool isUnitTargeted = false, int attackLevelClampDelta = 0)
static bool HasFirstPersonMode(Unit unit)
static bool HasUndispellableStun(Unit unit)
internal static bool HasUnitTargetReveal(Unit viewer, Unit target)
internal static bool IgnoresActiveStun(Unit unit)
static bool IsEffectivelyStunned(Unit unit)
internal static bool IsFinite(Vector2 v)
static bool IsFirstPersonSecondaryWeapon(Unit unit)
internal static bool IsMoveableCast(Unit unit)
internal static bool IsProtectedByActiveDash(Unit caster, Unit target, int attackLevel, int clampDelta = 0, bool blocksEqualLevel = true)
internal static bool IsRootImmuneDash(Unit unit, DashState dash)
static bool IsRoundHero(Unit u)
internal static int ItemDamageCode(ItemId itemId)
internal static int MatchupLevelBonus(Unit actor, Unit opponent, bool isItem = false)
internal static Order ReadBufferedOrder(BinaryReader r, Simulation sim, Unit caster, bool allowNone = false, bool allowPassiveCast = false, string errMsg = "Bad buffered order.")
internal static Vector2 ReadFiniteVector(BinaryReader r, string name)
internal static void ReadTargetIds(BinaryReader r, Simulation sim, List<int> ids, int forbidId = -1, bool unique = false, bool strictLessThanUnitCount = false, string errMsg = "Bad target id.")
static bool RevealsInvisibleStalkers(Unit viewer)
internal static float RouteLength(Vector2 from, List<Vector2> points)
internal static float RouteLength(Vector2 from, ReadOnlySpan<Vector2> points)
static Vector2 SafeDirection(Vector2 from, Vector2 to, Vector2 fallback, out double distance)
static Vector2 SafeForward(Unit unit)
internal static Vector2 SafeForwardOr(Vector2 primary, Vector2 fallback)
internal static Vector2 SlidePath(MapNavGrid nav, Vector2 start, Vector2 dir, float distance)
internal static Vector2 SlideStep(MapNavGrid nav, Vector2 pos, Vector2 dir, float step)
internal static Vector2 StepDirectionToward(Vector2 current, Vector2 goal, float maxStepRad)
internal static void StepFacingToward(Unit unit, Vector2 direction, float turnRateScale, float dt)
internal static bool TryDirection(Vector2 from, Vector2 to, out Vector2 direction, out double distance)
internal static bool TryStepEllipseEntry(float hitRadius, float forwardRadius, float along, float perpSq, float stepLength, out float entry, float targetHullRadius = 24f)
internal static bool TryValidateInterpTrailer(ArraySegment<byte> state, out int trailerOffset, out int trailerLen, out bool paused, out sbyte pauseTeam, out bool briefingPaused)
static bool UsesInteractiveMapProps(Unit unit)
internal static void Write(BinaryWriter w, Vector2 v)
internal static void WriteBufferedOrder(BinaryWriter w, Order o)
internal static void WriteTargetIds(BinaryWriter w, IReadOnlyList<int> ids)
bool AreConductivePropsElectrified { get; }
bool AreNightLightsDisabled { get; }
IReadOnlyList<DynamicMapProp> DynamicProps { get; }
IReadOnlyList<ElectrifiedMapProp> ElectrifiedProps { get; }
IReadOnlyList<SimEvent> Events { get; }
bool HideSecretSoloSandboxContent { get; }
bool IsAngraIntroActive { get; }
bool IsCombatFrozenByRoundEvent { get; }
internal bool IsCurrentActionCombo { get; }
internal bool IsCurrentDamageOverTime { get; }
bool IsEventBriefingPaused { get; }
bool IsFreeForAll { get; }
internal bool IsInRedirectedDamage { get; }
bool IsMansionFinaleActive { get; }
bool IsNight { get; }
bool IsNightForced { get; }
bool IsSimulationPaused { get; }
internal bool IsStartingForcedAngraMainyu { get; }
internal bool IsStartingForcedPepsimanRace { get; }
internal bool IsStartingForcedTohnoMansionEvent { get; }
MapNavGrid Nav { get; set; }
IReadOnlyList<Projectile> Projectiles { get; }
IReadOnlyList<Unit> Units { get; }
bool Wtf { get; set; }
bool AcknowledgeEventBriefing(Unit hero)
internal Simulation.DamageAttributionScope Acting(Unit unit, Ability ability)
internal Simulation.DamageAttributionScope Acting(Unit unit, int abilityIndex)
internal void ActivateVanishHide(Unit hero, VanishStepModifier vanish)
Ability ActiveForm(Unit unit, int index)
void AddHolyGrailShards(Unit hero, int amount, bool grantYellowTalent = true)
bool AddRoundWin(int team)
void AddSakuraStageDamage(float delta, Unit sourceMaster = null)
bool AddTalentCurrency(Unit hero, TalentTier tier, int amount)
bool AllowsAbilityInVoidTrial(Unit unit, Ability ability)
bool Apply(Unit unit, InputFrame frame)
bool Apply(Unit unit, Order order)
float ApplyDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false, float preResistanceAmount = -1f, bool isDirect = true, bool breaksInvisibility = true, bool triggerReactions = true)
DefenseModifier ApplyDefense(Unit target, Unit caster, int level, float duration, float angle, ParryKind parry, Ability source = null, bool persistent = false, bool projectilesOnly = false, bool bypassedByUnitTarget = false, bool interceptsUnitTargetCasts = false)
internal void ApplyHeavySlashSlow(Unit target, Unit caster, IkkiT ability)
internal void ApplyHitogamiPoisonTick(Unit caster, Unit target, float rawDamage)
void ApplyKnockback(Unit target, Unit caster, Vector2 direction, float distance, float duration, float height = 0f, bool isDirect = true, Ability source = null, bool passThroughTerrain = false, bool sweepEnemies = false, float startHeight = 0f)
float ApplyMagicalDamage(Unit source, Unit target, float rawAmount, bool bypassInvulnerability = false, bool isDirect = true, bool breaksInvisibility = true, bool triggerReactions = true)
T ApplyModifier<T>(Unit target, Unit caster, float duration, bool isDirect = true, bool bypassInvulnerability = false)
float ApplyRedirectedDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false)
VespaBleedModifier ApplySkillBleed(Unit caster, Unit target, int stacks, float duration = 9f, int maxStacks = 20, float statMultiplier = 0.09f, int stackDecay = 2, bool scaleWithStrength = false, bool allowFriendly = false)
float ApplyStoredDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false, bool isDirect = true, bool breaksInvisibility = true, bool triggerReactions = true)
bool AreAllies(Unit a, Unit b)
bool AreDashesBlockedByBuildings(Unit unit = null)
bool AreHostile(Unit a, Unit b)
internal int AttackingAbilityIndex(Unit attacker, Ability hint)
internal int BatProjectilesInArc(Unit batter, Vector2 aimDirection, float radius, float angle, int maxEnemyLevel, float minSpeed, float speedMultiplier, float minRemainingDistance, float bonusDuration, int levelBonus, int maxLevelCap, bool includeOwn, bool includeAlly, bool includeEnemy, List<Projectile> outBatted = null, bool skipUnitTargetedEnemy = false, List<int> skipProjectileIds = null)
internal Simulation.DamageAttributionScope BeginAbilityDamageScope(Unit owner, Ability ability)
internal Simulation.DamageAttributionScope BeginAbilityDamageScope(Unit owner, int abilityIndex)
internal void BeginAngraMainyuEvent(bool openBriefing = true)
internal Simulation.DamageAttributionScope BeginDamageScope(int code, bool fromMaster = false, bool isCombo = false)
internal Simulation.DamageAttributionScope BeginDamageScope(int code, DamageSourceKind source, bool fromMaster = false, bool isCombo = false)
internal Simulation.DamageAttributionScope BeginDamageSourceScope(DamageSourceKind source)
bool BeginEventBriefing(RoundEventId eventId)
internal Simulation.DamageAttributionScope BeginItemDamageScope(ItemId itemId, DamageSourceKind source = DamageSourceKind.Item)
internal Simulation.DamageAttributionScope BeginMasterDamageScope(Unit master, Ability ability)
internal void BeginPepsimanRaceEvent()
DynamicMapProp BeginPropCarry(int propId, Unit owner)
void BreakMapProp(int propId)
bool BuyDuelBlackMarketItem(Unit hero, ItemId item)
bool BuyDuelOffer(Unit hero, DuelMerchantOffer offer)
bool BuyHeroRelic(Unit hero)
bool BuyMasterSeal(Unit hero)
bool BuyShopItem(Unit hero, ItemId id)
bool CanAffect(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false)
bool CanCastHiddenItem(Unit unit, ItemId id)
bool CanCombineItemSlots(Unit hero, int slotA, int slotB, out ItemSynthesisRecipe recipe, out ItemCombineFailReason reason)
internal bool CanDirectTraverseWithTerrainBypass(Unit mover, Vector2 from, Vector2 to)
internal bool CanDisplaceAfterHit(Unit caster, Unit target, float preHitHealth, float finalDamage)
bool CanHitEnemy(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false)
bool CanReceiveItem(Unit hero, ItemId id, bool projected = false, bool allowStash = true)
bool CanStartTriadDuel()
bool CanTransferItem(Unit sender, int fromSlot, Unit recipient, out ItemTransferFailReason reason, bool wholeStack = false)
bool CanUseItemSynthesis(Unit hero)
internal void CancelAbilityShadow(Unit unit)
void CancelCast(Unit unit, bool startCooldown)
internal void CancelHeroActiveState(Unit hero, bool cancelCastWithCooldown)
internal void CaptureModifierSource(Unit caster, Ability explicitSource, out ModifierSourceKind kind, out short index)
bool CaptureWorldRewindCheckpoint(Unit owner, int abilityIndex)
internal Vector2 ClampBlink(Vector2 from, Vector2 desired)
internal Vector2 ClampFreePathToArena(Vector2 from, Vector2 desired)
internal void CleanupActiveBigPepsiCansOnRoundReset()
internal void CleanupAngraMainyuEvent()
internal void CleanupPepsimanRace(bool keepLastResult)
internal void ClearAllMasterDuelState()
internal void ClearDustTrueSightZones()
internal void ClearHallucinationSquashesFor(int victimUnitId, bool bigBobOnly = false, bool regularOnly = false)
internal void ClearPendingClashOutcomes()
void ClearWorldRewindBuffer()
void ClearWorldRewindCheckpoint(Unit owner, int abilityIndex)
bool CombineItemSlots(Unit hero, int slotA, int slotB)
internal void CompleteAngraSakuraAbsorption(Unit victim)
void CompleteCast(Unit unit, bool notifyReaction = false)
internal Vector2 ComputeDuelLobbySpawn(Unit hero)
int ComputeGoldGain(Unit hero, int baseAmount)
internal Vector2 ComputeTeamBaseSpawn(Unit hero)
internal int CountActiveHallucinationSquashes(int victimUnitId, bool bigBobOnly = false, bool regularOnly = false)
int CountDarkSakurasInMatch()
int CountTeamRoundHeroes(int team)
internal void CreditSakuraEvolutionDamage(Unit attackerHero, float delta)
CastRef CurrentCast(Unit unit, Ability ability)
CastRef CurrentCast(Unit unit, int abilityIndex)
internal void DamageWardHit(Unit hero, Unit ward)
void DestroyProjectile(Projectile p, bool silent = true, ProjectileEnd reason = ProjectileEnd.Manual)
internal void DetonateBigPepsiCan(Unit vehicle)
internal void DetonateHitogamiRat(Unit rat, Vector2 blastPos)
internal void DetonateSquashImpact(Unit squash, Vector2 landPos)
internal float DetonateTremorBurst(Unit burster, Unit target, bool allowFriendly, bool forceScorch, float maxStunDuration, out bool triggeredScorch, TremorBurstPart part = default)
internal void DevourGrailShards(Unit master, int amount)
bool DiscardItem(Unit hero, int slot)
void Dispel(Unit target, bool strong, bool buffs = false, bool debuffs = true)
internal void DisplaceUnit(Unit unit, Ability source = null)
internal Unit EffectiveProjectileAttacker(Projectile p, Unit fallbackSource)
void ElectrifyMapProp(int propId, Unit caster, float duration, float shockRange, float shockDamage, float shockStun, float shockIcd = 2f, float targetIcd = 1.4f, float shockSlowPercent = 0f, float shockSlowDuration = 0f)
internal void EmitEvent(int unitId, SimEventKind kind, int abilityIndex = -1, DashEnd dashEnd = DashEnd.Completed, Vector2 position = default, int secondaryId = -1)
internal void EndDash(Unit unit, DashEnd reason)
void EndRound(int winner, RoundEndReason reason = RoundEndReason.Forced)
internal float EstimateHitDamage(Unit source, Unit target, float rawAmount, bool magical)
internal bool EvadesClash(Unit unit, int level, Unit opponent, int opponentAbility, in CastRef opponentCast, int opponentAttackId, int opponentLevel)
internal bool ExecuteBigPepsiCan(Unit caster, int slot)
internal bool ExecuteDuelSquashRain(Unit caster, int slot)
internal bool ExecuteDuelTagIn(Unit ally, int slot)
internal bool ExecuteDuelTomato(Unit caster, int slot, Vector2 point)
internal void ExecuteGuaranteedKill(Unit caster, Unit target, int abilityIndex)
internal bool ExecutePepsimanCanThrow(Unit caster, int slot, ItemId canId, int targetUnitId)
internal void ExecuteReactionCharm(Unit parent, ReactionCharmModifier charm)
Vector2 FindClearSpace(Unit unit, Vector2 desired)
DynamicMapProp FindDynamicProp(int propId)
Unit FindTeamVoidMansionHero(int team, int excludeUnitId = -1)
internal void FinishDanteClock(Unit hero, DanteClockModifier dante)
internal void FinishKaleidoscope(Unit hero, KaleidoscopeModifier mod)
internal void FinishPepsimanEventOnRoundEnd(int winnerTeam)
internal void FlushClashOutcomes()
internal void ForceCompleteCast(Unit caster, Ability ability)
void ForceEndHeroCombos(Unit hero)
internal void ForceKill(Unit unit, bool preventRevive = false)
void GetArenaBounds(Vector2 referencePos, out Vector2 min, out Vector2 max)
int GetBaseShopBaseCost(Unit hero, ItemId id)
int GetBaseShopItemCost(Unit hero, ItemId id)
Unit GetControlledCompanion(Unit unit)
Unit GetDrivenVehicle(Unit unit)
Unit GetHero(Unit unit)
int GetHeroRelicCost(Unit hero)
MapPropKind GetMapPropKind(int propId)
Unit GetMaster(Unit unit)
int GetMasterRefreshSealsCost(Unit hero)
int GetMasterSealShopCost(Unit hero)
Unit GetMasterTargetHero(Unit unit)
Unit GetPossessedUnit(Unit possessor)
Unit GetPossessorHero(Unit victim)
int GetSellRefund(Unit hero, int slot, bool wholeStack = false)
internal Unit GetSharedHealthPartner(Unit unit)
int GetShopItemStock(int team, ItemId id, out int maxStock, out float restockRemaining)
Unit GetTriadControlledHero(Unit unit)
Unit GetTriadControlledMaster(Unit unit)
TriadRole GetTriadRole(Unit unit)
Unit GetUnit(int id)
VisionProfile GetUnitVision(Unit unit)
bool GiveBigPepsiCanForTesting(Unit hero)
bool GiveBlackMarketLot(Unit hero, ItemId item)
bool GiveHeroRelic(Unit hero)
bool GiveNanatsuyoruForTesting(Unit hero)
internal bool GrantProjectedItem(Unit hero, ItemId id)
internal void HandlePepsimanVendingHit(Unit machine, Unit source)
internal bool HasActiveHallucinationSquash(int victimUnitId, bool bigBobOnly = false, bool regularOnly = false)
internal bool HasActiveTerrainBypass(Unit mover)
bool HasAnyDarkSakuraInMatch()
internal bool HasAnySharedBuildingRift()
bool HasDirectTeamVisionOfPoint(Vector2 pos, int viewerTeam)
bool HasInteractivePropBatter()
bool HasKiritsuguMaster(Unit hero)
bool HasLenOrderCancel(Unit unit)
bool HasLenStealth(Unit unit)
internal bool HasMansionFullVision(Unit unit)
bool HasModifierFogReveal(Unit target, int viewerTeam)
bool HasModifierTrueSightReveal(Unit target, int viewerTeam)
bool HasModifierTrueSightRevealFor(Unit target, Unit viewer)
bool HasOwnBuildingRift(Unit hero, int buildingId)
bool HasSharedBuildingRift(int buildingId)
bool HasSightFor(Unit viewer, Vector2 point, bool ignoreWardsAndZone = false)
bool HasTeamEnemyFogVision(int viewerTeam)
bool HasTeamInfestedBuilding(Unit viewer, int buildingId)
bool HasTeamInfestedBuilding(int team, int buildingId)
internal bool HasTeamSharedEnemyGold(int viewerTeam, Unit excludeUnit = null)
internal bool HasTeamSharedEnemyInspection(int viewerTeam, Unit excludeUnit = null)
bool HasTeamSight(Vector2 point, int viewerTeam, bool ignoreWardsAndZone = false)
bool HasTeamTargetReveal(Unit target, int viewerTeam)
bool HasTrueSight(Unit target, int viewerTeam)
bool HasTrueSightAtPoint(Vector2 point, Unit viewer)
bool HasTrueSightAtPoint(Vector2 point, int viewerTeam)
bool HasTrueSightFor(Unit target, Unit viewer)
bool HasUnitCollision(Unit unit)
bool HasUpgradedLenStealth(Unit unit)
float Heal(Unit target, float amount, bool bypassInterceptors = false)
Unit HealthPoolUnit(Unit unit)
bool HidesHud(Unit unit)
bool HidesOutOfSightAllies(Unit viewer)
internal void InterruptHeroForSupportTeleport(Unit hero)
bool IsAbilityBlockedInDuel(Unit unit, Ability ability)
bool IsAbilityCastBlockedByModifiers(Unit caster, Ability ability, CastTarget target, out string reason)
bool IsBenchedInDuel(Unit unit)
bool IsCamouflagedFrom(Unit target, Unit viewer)
bool IsCamouflagedFrom(Unit target, int viewerTeam)
internal bool IsComboStun(Unit caster, Modifier stunModifier)
internal bool IsCounterBlocked(Unit attacker, Unit target)
bool IsDeadMansionSpectator(Unit viewer)
bool IsDirectOnlyFrom(Unit target, Unit attacker)
bool IsDirectOnlyFrom(Unit target, int attackerTeam)
bool IsDuelDirectBlackMarketOpen(Unit hero)
bool IsDuelistOwnMasterInDuel(Unit master)
bool IsHarmPrevented(Unit attacker, Unit target)
bool IsInBaseShop(Unit hero)
bool IsInEnemyBase(Unit hero)
bool IsInOwnBase(Unit hero)
bool IsInVoidTrial(Unit unit)
bool IsItemLockedInDuel(Unit unit, ItemSlot item)
internal bool IsKnockbackBlocked(Unit target, Unit attacker = null)
internal bool IsMansionTriggerVictoryPending()
bool IsMapPropAtOrigin(int propId)
bool IsMapPropAvailable(int propId)
bool IsMapPropIntact(int propId)
bool IsMasterAbilityLockedInDuel(Unit master, Ability ability)
bool IsMasterBlockedInMansionEvent(Unit unit)
bool IsPhysicallyInOwnBase(Unit hero)
internal bool IsPointBlockedByDynamicObstacle(Unit mover, Vector2 point, float moverRadius)
internal bool IsPointInTerrainBypass(Unit mover, Vector2 point)
bool IsProjectileHostileTo(Projectile p, Unit target)
bool IsPropElectrified(int propId)
internal bool IsSkillControlIntercepted(Unit source, Unit target, Ability sourceAbility)
internal bool IsSkillFollowUpBlocked(Unit attacker, Unit target, bool includeGraze)
bool IsSlotVisible(Unit unit, int abilityIndex)
internal bool IsStunBlocked(Unit target, Unit caster, Modifier stunModifier)
internal bool IsValidAttackTarget(Unit hero, Unit target)
internal bool IsValidPepsimanCanTarget(Unit caster, ItemId canId, Unit target)
bool IsVisibleTo(Unit target, Unit viewer)
bool IsVisibleToAnyEnemy(Unit target)
bool IsVisibleToTeam(Unit target, int viewerTeam)
bool IsVisionIsolated(Unit viewer)
bool IssueAttackMove(Unit unit, Vector2 point, bool allowCancel = true)
bool IssueCast(Unit unit, Ability ability, CastTarget target)
bool IssueMove(Unit unit, Vector2 point, bool allowCancel = true, bool hasFacingAngle = false, float facingAngle = 0f, bool jumpRequested = false, bool directDirectionalMove = false)
bool IssueStop(Unit unit)
internal bool KeepsUnbreakableDash(Unit unit, bool lost, int opponentAttackId, bool opponentIsCombo = false)
bool KillTrainingUnit(Unit unit)
void LandMapProp(int propId, Vector2 landingPos, float yawRad)
Projectile LaunchProjectile(Unit source, Ability ability, Vector2 direction, float speed, float distance, float duration, bool slowImmune = false)
Projectile LaunchProjectile(Unit source, Ability ability, Vector2 direction, float speed, float distance, float duration, ProjectileParams p, bool slowImmune = false, Vector2? origin = null, ItemId sourceItem = ItemId.None)
Projectile LaunchTrackingProjectile(Unit source, Ability ability, Unit target, float speed, float duration, ProjectileParams p, float distance = 1000000000f, bool slowImmune = false, Vector2? origin = null, ItemId sourceItem = ItemId.None)
internal Vector2 MasterHoldingOrigin(int slot, int team)
internal void NotifyCastObservers(Unit caster, Ability ability)
internal void NotifyCastStarted(Unit caster)
internal void NotifyDeathRecapChanged()
internal void NotifyDefenseBlockedDamage(Unit target, DefenseModifier defense, float blockedDamage, bool parried, Ability attackerAbility = null, Unit attacker = null, bool isProjectile = false, bool isDash = false, int attackLevel = 0, Unit attackerAbilityOwner = null)
internal void NotifyDuelMasterAbilityUsed(Unit casterMaster, MasterAbilityBase ability)
internal void NotifyItemUsed(Unit caster, ItemId itemId = ItemId.None)
internal void NotifyMansionEventEnded(int mansionOutcome, bool restarted = false, bool immediateAwakening = false)
internal void NotifyMapPropUnitImpact(int propId, Unit hitTarget, Vector2 impactPos, Vector2 travelDir)
internal bool NotifyProjectileLostClash(Projectile losing, Projectile winningProjectile, Unit winningDasher, float contactT)
internal void NotifyUnitStunned(Unit target, Unit caster, Modifier stunModifier)
internal void OnAngraBossKilled(Unit boss, Unit killerHero)
internal void OnPepsimanCanProjectileHit(Unit source, Projectile proj)
internal void OnPepsimanHeroTookDamage(Unit hero, Unit source, float dealt)
void OnRoundStart()
internal void OnTriadDuelistTookDamage(Unit victim, Unit source, float dealt, bool isDoT)
internal bool ParryProjectile(Projectile p, int team, Vector2 normal, Unit parrier, Unit redirectTarget = null)
bool PlaceBlackMarketBid(Unit hero, int lotIndex, int amount)
bool PlaceDuelBet(Unit hero, int targetTeam, int amount)
internal bool PredictDamageHit(Unit caster, Unit target, float amount, float preResistanceAmount = -1f, bool isDirect = true)
bool PrepareCommandBook(Unit unit, int condSlot, int effSlot, int powSlot, int slotIndex = -1)
internal bool ProjectileEngagesIgnoringHigherClash(Projectile p)
Projectile ProjectileOf(Unit source, Ability ability)
float ProjectileSpeedScale(Projectile p)
internal ActiveHit PushActiveHit(HitVia via, int sourceId, int abilityIndex, int level, CastRef cast, bool levelLocked = false)
internal void QueueClashOutcome(Unit a, DashState da, ClashOutcome aOutcome, Unit b, DashState db, bool viaDefense, int defenseLevel = 0)
internal void QueueClashOutcome(Unit a, int aAbility, CastRef aCast, ClashOutcome aOutcome, Unit b, int bAbility, CastRef bCast, bool viaDefense, int defenseLevel = 0)
internal void QueueProjectilePoolReturn(Projectile p)
int QueuedCountForSlot(Unit unit, int abilityIndex)
void ReadDeathRecaps(BinaryReader r)
internal void ReadDustTrueSightZones(BinaryReader r)
internal void ReadDynamicProps(BinaryReader r)
void ReadState(BinaryReader r)
internal void RecordBlink(Unit unit, Vector2 from)
internal float RecordBlockedBarrierDamage(Unit attacker, Unit hpTarget, float barrierAbsorbed, float overflowDamage, Unit struckUnit = null, bool recordSharedPair = false)
internal void RecordCastExecute(Unit unit, int abilityIndex)
internal void RecordCastStart(Unit unit, int abilityIndex)
internal void RecordDashEnd(Unit unit, int abilityIndex, DashEnd reason)
internal void RecordParry(Unit unit)
void RecordSakuraDevouredBody(int count = 1)
internal int ReflectProjectilesInArc(Unit parrier, Vector2 direction, float radius, float angle, int maxLevel)
bool RefreshMasterSeals(Unit hero)
internal void RegisterDustTrueSightZone(Vector2 center, float radius, int team, float duration, int ownerId = -1)
void ReleaseDynamicOverlay()
void Rematch()
void RemoveDefense(Unit target, Ability source)
internal void RemoveHeavySlashSlows(Unit caster, int castId)
void RemoveTemporaryPropsInSnowSlot(int slot)
internal Modifier RentPooledModifier(int modTypeId)
internal Projectile RentProjectile()
bool RepairTriadMalfunction(Unit actor, TriadMalfunction malfunction)
internal void RepelEnemyProjectiles(Unit caster, Vector2 center, float radius)
bool RequestWorldRewind(Unit requester, int abilityIndex, long referenceTick = -1)
void ResetFirstRoundForMatchStart()
internal void ResetMapProps()
void ResetOncePerRound(Unit hero)
bool ResetTalents(Unit hero, bool refundCurrency = true)
internal void ResetUnitTransientEventsAndProjectiles(Unit u)
internal void ResolveAngraGrailVictory()
void ResolveBlackMarketAuction()
DefenseResult ResolveDefense(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, out Vector2 normal, Vector2? targetPosition = null, bool isProjectile = false, float blockedDamage = 0f, Ability attackerAbility = null, Unit attacker = null, int attackLevelClampDelta = 0, bool zeroLevelBlocked = false, bool isUnitTargeted = false)
internal DefenseResult ResolveDefenseInternal(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, bool isProjectile, out Vector2 normal, out DefenseModifier resolvedDefense, Vector2? targetPosition = null, Unit attacker = null, int attackLevelClampDelta = 0, bool zeroLevelBlocked = false, bool isUnitTargeted = false, bool isItemAttack = false, bool ignoreMatchupLevelBonus = false, bool allowDegradedZero = true)
internal Vector2 ResolveNearestInCurrentZone(Vector2 origin, Vector2 desired)
int ResolveTriadCastTargetId(Unit duelist, Ability ability, Vector2 handsPos, int handsHoverId)
int ResolveTriadItemEnemyTargetId(Unit duelist, Vector2 handsPos, int handsHoverId)
void RestartRound()
void RestoreTrainingUnits()
internal void ReturnHeroToDuelLobbyFromVoid(Unit hero, Vector2? overridePos = null, Vector2? overrideFacing = null)
internal void ReturnIntrudingDuelAlly(Unit ally)
internal void ReturnPooledModifier(Modifier m)
internal void ReturnProjectile(Projectile p)
internal float Roll(Unit unit, int salt)
internal bool RollTohnoMansionSatsujinkiOutcome(out float finalChance, out float rollPercent, out int mansionOutcome)
Vector2 SeenPosition(Unit attacker, Unit target)
bool SelectBountyTarget(Unit unit, int targetUnitId)
bool SelectCommandBookSlot(Unit unit, int slotIndex)
bool SelectMasterRoute(Unit unit, int routeId)
bool SelectRoundRule(Unit unit, int ruleId, int activationSeconds)
bool SelectTriadRole(Unit hero, TriadRole role)
bool SellItem(Unit hero, int slot, bool wholeStack = false)
void SetHeroLoadout(Unit hero, string heroLoadout, bool refill = true)
void SetMasterLoadout(Unit master, string masterLoadout, bool refill = true)
internal void SettleAfterFreePathing(Unit unit)
internal Vector2 SettleOnNav(Vector2 pos, byte requiredZone = 0, ushort requiredComponent = 0)
internal void SettleUnit(Unit unit)
internal float SharedCooldownRemaining(Unit hero, ItemId id)
internal bool ShouldCarryVoidTrialAcrossRound(Unit hero)
internal bool ShouldTriggerAngraMainyuRound()
internal bool ShouldTriggerPepsimanRaceRound()
internal bool ShouldTriggerTohnoMansionRound(out int triggerUnitId, out float chancePct, out float rollPct)
bool SkipAngraMainyuPhase()
bool SkipDuelEventTimer()
void SkipPepsimanStartDelay()
bool SkipTohnoMansionTimer()
internal Vector2 SlidePath(Unit unit, Vector2 start, Vector2 dir, float distance, int attackLevel = 0, int attackLevelClampDelta = 0)
internal Vector2 SlideStep(Unit unit, Vector2 pos, Vector2 dir, float step, int attackLevel = 0, int attackLevelClampDelta = 0)
Unit Spawn(int team, Vector2 position, float maxHealth, float moveSpeed, string loadout = null)
DynamicMapProp SpawnAirborneProp(Unit owner, MapPropKind kind, Vector2 position, float yawRad, float airDuration, float peakHeight, byte shieldLevel)
internal Unit SpawnHallucinationBigBob(Unit victim, Vector2 pos, float introFallDuration, float lifetime = 0f)
internal Unit SpawnHallucinationSquash(Unit victim, Vector2 pos, float lifetime)
Unit SpawnMaster(Unit hero, string masterLoadout)
internal Unit SpawnOrReuseCompanion(Unit ownerMaster, UnitKind kind, string loadout, float maxHealth, float moveSpeed)
internal Unit SpawnOrReuseCorruptedHero(Unit ownerMaster, string heroLoadout, float maxHealth, float moveSpeed, float strength, float agility, float intelligence, Unit controllerUnit = null)
internal Unit SpawnOrReuseObjective(Unit ownerHero, string loadout, Vector2 pos, float maxHp)
DynamicMapProp SpawnRestingProp(MapPropKind kind, Vector2 position, float yawRad, DynamicPropFlags flags = DynamicPropFlags.None)
bool SpendHolyGrailShard(Unit hero, int boon)
void StartAngraMainyuEventRound(bool showBriefing = true, int minDevouredBodies = 50)
void StartBlackMarketAuction()
internal void StartDash(Unit unit, Ability source, Vector2[] waypoints, float speed, DashParams p)
void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p, bool slowImmune = false)
void StartDuelEventRound(bool showBriefing = true)
internal void StartMansionFire()
void StartMatch(Vector2 team0Spawn, Vector2 team1Spawn, Vector2? captureZoneCenter = null, bool startRoundImmediately = true, float buyTime = 0f, IReadOnlyList<Vector2> captureZoneGrid = null, float zoneActivationDelay = 25f, uint? zoneRngSeed = null)
void StartPepsimanEventRound(bool showBriefing = true)
void StartRound()
internal void StartTeamItemCooldown(Unit caster, ItemId id, float cd)
void StartTohnoMansionEventRound(bool showBriefing = true)
void StartTriadDuelEventRound(bool showBriefing = true)
void Step()
internal void StepAngraMainyuEvent(float dt)
internal bool StepChaseMove(Unit unit, Vector2 goal)
internal void StepDustTrueSightZones(float dt)
internal bool StepFollowToward(Unit unit, Vector2 goal, float speed, float dt, out Vector2 moveDir, bool updateFacing = true)
internal bool StepFollowToward(Unit unit, Vector2 goal, float speed, float dt, out Vector2 moveDir, ref bool hasCachedWaypoint, ref Vector2 cachedWaypoint, ref Vector2 cachedGoal, ref byte repathTicks, bool updateFacing = true)
internal void StepPepsimanRace(float dt)
internal void StepTohnoMansionEvent(float dt, bool inBuyPhase)
internal void StepTohnoMansionFinale(float dt)
internal void StripDuelItems()
internal void StripPepsimanRaceCans()
internal void SummonStrashilkaHunter(Unit ownerHero, Unit mine, Unit victim)
internal void SummonStrashilkaSquash(Unit ownerHero, Unit mine, Unit victim)
internal bool SurvivedHit(Unit caster, Unit target, float preHitHealth, float finalDamage)
bool SwapItemSlots(Unit hero, int fromSlot, int toSlot)
internal void SyncAbilityDefense(Unit target, Ability source, int level, float angle)
internal void SyncAllDarkSakuraMaxMana(bool refillOnIncrease = false)
internal void SyncDynamicPropNav()
bool SyncEventBriefingRequiredMask(ulong connectedHumanMask)
internal void SyncHistoryFrom(RemoteInterpolation remote, int ownUnitId)
internal void SyncSakuraCount(bool evaluateStage = false)
internal void SyncSharedCompanionHealth(Unit owner)
internal void SyncTimeScales()
void SyncZelretchSword(Unit master)
DynamicMapProp TakeMapPropForLaunch(int propId, out bool wasAirborne)
bool ToggleAbilityMode(Unit unit, int abilityIndex)
bool ToggleMasterPassive(Unit hero)
internal bool TraceDashSegmentWithTerrainBypass(Unit mover, Vector2 from, Vector2 to, out Vector2 lastFree)
internal bool TraceDynamicObstacleSegment(Unit mover, Vector2 from, Vector2 to, float moverRadius, out Vector2 safe, out Vector2 normal)
bool TransferGold(Unit sender, Unit recipient, int amount)
bool TransferItem(Unit sender, int fromSlot, Unit recipient, bool wholeStack = false)
bool TransferStashToInventory(Unit hero)
internal void TriggerBleedOnSkillCast(Unit unit)
bool TryAddItem(Unit hero, ItemId id, bool preferMain = true)
internal bool TryBeginTohnoMansionFinale(bool isVictory, RoundEndReason reason)
internal bool TryBreachDynamicObstacles(Unit mover, Vector2 from, Vector2 to, float moverRadius, int attackLevel, int attackLevelClampDelta = 0)
internal bool TryBuildTerrainBypassPath(Unit mover, Vector2 from, Vector2 goal, List<Vector2> outWaypoints)
internal bool TryCarveTerrainBypassOnDash(Unit mover, DashState dash, Vector2 from, Vector2 wallStop, Vector2 dir)
internal bool TryClaimSharedPairDebuff(Unit originalTarget, Unit source, int debuffTag, out Unit hostTarget)
internal bool TryEnterTohnoMansionRound()
internal bool TryFindKnockbackPropHit(Vector2 prevPos, Vector2 desired, out int hitPropId, out Vector2 hitPos)
internal bool TryFindNavPath(Vector2 start, Vector2 goal, List<Vector2> waypoints, out Vector2 firstTarget)
bool TryFindPropSegmentHit(Vector2 from, Vector2 to, float radius, out int hitPropId, out Vector2 hitPoint, out Vector2 hitNormal)
bool TryFindPropSegmentHit(Vector2 from, Vector2 to, float radius, Func<int, MapPropKind, bool> filter, out int hitPropId, out Vector2 hitPoint, out Vector2 hitNormal)
bool TryFindSynthesisSlots(Unit hero, ItemId resultId, out int slotA, out int slotB, out ItemCombineFailReason reason)
bool TryGetElectrifiedProp(int propId, out ElectrifiedMapProp entry)
bool TryGetEnemyVisionIsolation(Unit viewer, out float visionCap)
bool TryGetEnemyVisionIsolation(int team, out float visionCap)
bool TryGetItemCastOrigin(Unit unit, ItemId id, Vector2 targetPoint, out Vector2 origin)
bool TryGetLiveMapPropPosition(int propId, out Vector2 position, out DynamicPropState state)
bool TryGetLocalIllusionState(Unit unit, out LocalIllusionState state)
bool TryGetMapPropInfo(int propId, out MapPropKind kind, out Vector2 position, out float radius, out bool isAirborne)
bool TryGetPersonalTargetVisionMultiplier(Unit viewer, Unit target, out float multiplier)
bool TryGetResourceBar(Unit unit, out ResourceBarState state, bool isOwnerViewer = true)
bool TryGetSecondaryResourceBar(Unit unit, out ResourceBarState state, bool isOwnerViewer = true)
internal bool TryInterceptUnitTargetedCast(Unit caster, Ability ability, CastTarget target)
internal DefenseResult TryResolveAirbornePropShield(Unit target, int effectiveAttack, Unit attacker, Vector2 attackPosition, Vector2? targetPosition)
internal bool TrySlideAlongTerrainBypass(Unit mover, Vector2 from, Vector2 goal, float budget, out Vector2 next)
internal bool TrySplitSharedPairBlockedHit(Unit hpUnit, Unit struckUnit, Unit attacker, float blockedDamage, out float extraDrain)
internal bool TryStartAbilityShadow(Unit unit, Unit target, bool fromAttackCommand = false)
internal bool TryStartMansionPhantomNanaya(TohnoMansionEventState ev, Unit victim, MansionIllusionSlot slot)
internal bool TryTriggerTriadMalfunction(int team, TriadMalfunction malfunction)
void TweenProjectileDirection(Projectile p, float degrees, float duration)
float UnitHeight(Unit unit)
bool UnlockTalent(Unit hero, int nodeIndex)
void UpdateCarriedProp(int propId, Vector2 pos, float aboveGround, float yawRad)
internal float UpdatePressLag(Unit unit, double viewTick)
bool UseItem(Unit unit, int slot, Vector2 point = default, int targetUnitId = -1)
bool VoteSkipEventBriefing(Unit hero)
void WarmupNavigation()
internal bool WasHitCountered(Unit attacker, Unit target, float dealt)
internal bool WasHitIntercepted(Unit attacker, Unit target)
void WriteDeathRecaps(BinaryWriter w)
internal void WriteDustTrueSightZones(BinaryWriter w)
internal void WriteDynamicProps(BinaryWriter w)
void WriteState(BinaryWriter w, bool includeHistory = true, bool includeDeathRecap = true, bool includeInterpTrailer = false)
```

### StandControllerAbility
```csharp
const float DefaultFrontOffset = 112f
const float DefaultShoulderOffset = 28f
const float StandAutoAttackRange = 340f
static Vector2 FrontPositionOf(Simulation sim, Unit owner, float forwardDist = 112f)
internal virtual bool HasSnapshotState { get; }
protected abstract int StandAttackHitCue { get; }
protected abstract int StandDismissCue { get; }
protected abstract string StandLoadout { get; }
protected abstract int StandRecallAfterStunCue { get; }
protected abstract int StandSummonCue { get; }
protected abstract int StandTeleportSyncCue { get; }
protected virtual bool AllowStandWhileOwnerHidden(Unit owner, bool standStunned)
protected virtual bool CanStandBasicAttackProxyAct(Simulation sim, Unit owner, Unit stand)
internal virtual void CancelActive(Simulation sim, Unit caster)
Vector2 ClampToLeash(Unit owner, Vector2 desired)
void DismissStand(Simulation sim, Unit owner, bool emitCue)
virtual float EffectiveLeashRange(Unit owner)
internal virtual void FollowAfterDashes(Simulation sim, Unit owner)
Unit GetActiveStand(Simulation sim)
protected virtual bool IsStandComboControlling(Unit owner)
protected virtual bool IsStandLeashBypassed(Unit owner)
bool IsStandStunned(Simulation sim)
internal virtual void OnOwnerKilled(Simulation sim, Unit caster)
protected abstract void OnStandResummonExpired(Simulation sim, Unit owner, Vector2 frontPos)
internal virtual void ReadState(BinaryReader r, Simulation sim, Unit caster)
internal virtual void ResetSnapshotState()
protected abstract void ResetStandCoreForBasicAttack(Unit stand)
protected abstract void ResetStandCoreOnDismiss(Unit stand)
protected abstract void ResetStandCoreOnStun(Unit stand)
protected virtual float ResolveAnchorGlideSpeed(Unit owner, Unit stand)
protected abstract void SetStandCoreReturning(Unit stand, bool returning)
protected virtual bool ShouldKeepStandActive(Unit owner)
internal virtual void StepAbility(Simulation sim, Unit owner, float dt, float cdDt)
internal virtual void StepAlways(Simulation sim, Unit owner)
protected abstract void StepStandCoreAction(Unit owner, Unit stand, float standDt)
internal virtual void WriteState(BinaryWriter w)
```

### StatusEffects
```csharp
static bool AddTremor(Simulation sim, Unit caster, Unit target, int stacks, in TremorParams p, TremorFlavor addedFlavors = TremorFlavor.None, float reverbAmpPerStack = 0f, bool allowFriendly = false, bool isDirect = false)
static bool ApplyBurn(Simulation sim, Unit caster, Unit target, int stacks, in BurnParams p, bool allowFriendly = false, bool isDirect = false, bool choke = false, Ability source = null)
static bool CanApplyStatus(Simulation sim, Unit caster, Unit target, bool isDirect, bool allowFriendly)
static void DealScorch(Simulation sim, Unit owner, Unit target, float damagePerBurn, TremorBurstPart part)
```

### TalentCatalog
```csharp
static readonly TalentNodeDef[] BillyTree
static readonly TalentNodeDef[] BrunoTree
static readonly TalentNodeDef[] DefaultTree
static readonly TalentNodeDef[] HassanTree
static readonly TalentNodeDef[] HeiTree
static readonly TalentNodeDef[] IkkiTree
static readonly TalentNodeDef[] KiraTree
const byte LeftYellowGroup = 1
static readonly TalentNodeDef[] LeiHengTree
static readonly TalentNodeDef[] LiShuwenTree
const int MaxCurrency = 999
static readonly TalentNodeDef[] MetalBatTree
const byte NoExclusiveGroup = 0
static readonly TalentNodeDef[] OkadaTree
const int RedCount = 2
const byte RedGroup = 3
static readonly TalentNodeDef[] RicardoTree
const byte RightYellowGroup = 2
static readonly TalentNodeDef[] RohanTree
static readonly TalentNodeDef[] TohnoShikiTree
const int TotalCount = 14
static readonly TalentNodeDef[] ValencinaTree
const ushort ValidMask = 16383
static readonly TalentNodeDef[] VespaTree
const int WhiteCount = 8
const int YellowCount = 4
static readonly TalentNodeDef[] ZenitsuTree
static bool ArePrerequisitesMet(string loadout, ushort unlockedMask, int nodeIndex)
static string AutoUnlockReason(string loadout, int nodeIndex)
static bool CanUnlock(Unit hero, int nodeIndex)
static bool CanUnlock(Simulation sim, Unit hero, int nodeIndex)
static int CountTierNodes(string loadout, TalentTier tier, int variant = 0)
static int CountUnlocked(ushort unlockedMask, TalentTier tier, string loadout = null, int variant = 0)
static int CountUnlockedTotal(ushort unlockedMask, string loadout = null, int variant = 0)
static int CountVisibleNodes(string loadout, int variant = 0)
static bool HasAnyUnlockable(Unit hero)
static bool HasAnyUnlockable(Simulation sim, Unit hero)
static bool HasManualNodesInTier(string loadout, TalentTier tier)
static bool IsDisabled(string loadout, int nodeIndex)
static bool IsExcluded(string loadout, ushort unlockedMask, int nodeIndex)
static bool IsNodeVisibleInVariant(string loadout, int variant, int nodeIndex)
static int ResolveTreeVariant(Unit hero)
static int SpendableTalentCurrency(Unit hero)
static IReadOnlyList<TalentNodeDef> TreeForHero(string loadout)
static bool TryGetExcludedBy(string loadout, ushort unlockedMask, int nodeIndex, out int chosenIndex)
static bool TryGetNode(string loadout, int index, out TalentNodeDef node)
static bool TryGetUnavailableReason(Simulation sim, Unit hero, int nodeIndex, out string reason)
static bool UsesManualCurrency(string loadout)
```

### TrainingDummyState
```csharp
const float AutoHealDelay = 2f
const float ComboResetDelay = 2f
static int ApplyLevelMode(Unit unit, int level)
float ComboDps { get; }
void ClearDummyDefense(Unit unit)
bool IsDummyHero(Simulation sim, Unit unit)
bool IsInfiniteHpTarget(Simulation sim, Unit unit)
void ResetCombo()
void SyncEnemyCombatLevels(Simulation sim)
```

### TremorBurstPart
```csharp
static TremorBurstPart Whole { get; }
readonly int Count
readonly int Index
bool IsFinal { get; }
int PartsLeft { get; }
float Share { get; }
```

### TremorModifier
```csharp
const float DefaultReverbDamageAmpPerStack = 2f
static TremorModifier Of(Unit unit)
float IncomingDamageAmpPercent { get; }
bool CanDispel(bool strong, bool buffs, bool debuffs)
```

### TremorParams
```csharp
readonly float Duration
readonly int MaxStacks
readonly float StunPerStack
```

### Unit
```csharp
const float DefaultMoveSpeedCap = 550f
const int MaxBufferedOrders = 2
const byte ModCapCooldownTickRate = 2
const byte ModCapStepPostCooldown = 1
const int TimeChannelCount = 5
internal static byte GetModifierOverrideCaps(Type type)
IReadOnlyList<Ability> Abilities { get; }
float Agility { get; }
internal bool AllowsDeadAllyCompanionControl { get; }
bool AllowsZeroLevelReduction { get; }
bool AppearsDeadToEnemies { get; }
bool AreMasterAbilitiesRevoked { get; }
bool ArePassivesDisabled { get; }
bool AreSealsRevoked { get; }
float Barrier { get; }
float BaseShopDiscountPercent { get; }
float BaseTimeScale { get; set; }
bool BlocksComboAbilities { get; }
bool BlocksRoundEnd { get; }
int BufferedOrderCount { get; }
IReadOnlyList<Order> BufferedOrders { get; }
bool CanInspectEnemies { get; }
bool CanSeeEnemyGold { get; }
int CombatLevelBonus { get; }
Ability ComboProtectedSourceAbility { get; }
int CompanionControllerHeroId { get; }
float CooldownMultiplier { get; }
bool CorpseDevoured { get; set; }
float CurrentMoveSpeed { get; }
float CurrentTurnRate { get; }
float DashSpeedMultiplier { get; }
int DefenseLevelBonus { get; }
float DeferredDamage { get; }
Ability DirectOnlySourceAbility { get; }
int EffectiveAttackTeam { get; }
float ExtraHullRadius { get; }
bool GrantsEnemyFogVision { get; }
int HardCombatLevelCap { get; }
bool HasActionBlocker { get; }
bool HasBlackMarketGuard { get; }
bool HasFreePathing { get; }
bool HasModifierActionBlocker { get; }
bool HasOrderBlockingAbility { get; }
bool HasPendingCast { get; }
bool HasPendingItem { get; }
bool HasUnitCollision { get; }
bool HealingDisabled { get; }
float HealingMultiplier { get; }
float Health { get; set; }
bool HidesHealthFromEnemies { get; }
bool IgnoresGroundObjectTriggers { get; }
bool IgnoresTrueSight { get; }
bool InFreeForAll { get; }
float IncomingDamageMultiplier { get; }
float IncomingDamageReduction { get; }
float IncomingHealingMultiplier { get; }
float Intelligence { get; }
ReadOnlySpan<ItemSlot> Inventory { get; }
bool IsAlive { get; }
bool IsAnchored { get; }
bool IsCamouflageDirectOnly { get; }
bool IsCamouflaged { get; }
bool IsComboAnchored { get; }
bool IsComboProtected { get; }
bool IsCorruptedHero { get; }
bool IsCorruptedOrOwnedByCorrupted { get; }
bool IsDirectOnly { get; }
bool IsDisarmed { get; }
bool IsHeroCombatant { get; }
bool IsHiddenByItem { get; }
bool IsHiddenFromMap { get; }
bool IsInvisible { get; }
bool IsProtected { get; }
bool IsRooted { get; }
bool IsSilenced { get; }
bool IsStunned { get; }
bool IsTargetable { get; }
bool IsTeleportLocked { get; }
int ItemCombatLevelBonus { get; }
float ItemCooldownMultiplier { get; }
int ItemDefenseLevelBonus { get; }
float MagicResistance { get; set; }
float MaxBarrier { get; }
float MaxHealth { get; set; }
float MaxHostileUnitTargetRange { get; }
float MaxStunRemaining { get; }
IReadOnlyList<Modifier> Modifiers { get; }
Vector2? MoveTarget { get; set; }
IReadOnlyList<Vector2> MoveWaypoints { get; }
float OutgoingDamageMultiplier { get; }
bool PausesDefeatTimer { get; }
float PoisonedHealth { get; }
int PossessedAttackTeam { get; }
int PossessedByHeroId { get; }
bool PreventsMasterReturn { get; }
float ResourceGainMultiplier { get; }
bool RevealsOwnerToEnemies { get; }
bool SharesOwnerHealth { get; }
float Strength { get; }
float TimeScale { get; set; }
int TotalTalentCurrency { get; }
internal int VisualSnapCount { get; }
internal float AbsorbBarrierDamage(float amount, Unit source = null, bool isDamageOverTime = false, Vector2? attackTravel = null, Simulation sim = null)
T AddAbility<T>(T ability)
internal float BarrierFor(Unit source, bool isDamageOverTime = false, Vector2? attackTravel = null)
bool BlocksItemUse(ItemId id)
internal void BufferOrder(Order order, double viewTick = -1)
internal void ClearAbilities()
void ClearAllChannelMultipliers()
internal void ClearBufferedOrders()
void ClearChannelMultiplier(TimeChannel channel)
internal void ClearDeathRecap()
internal void ClearItemCooldowns()
internal void ClearPendingCast()
internal void ClearPendingItem()
internal void ClearRollingDamageLog()
internal void ClearTalents()
int CombatLevelBonusFor(int baseLevel, Modifier exclude = null)
int DefenseLevelBonusFor(int baseLevel)
internal Order DequeueBufferedOrderAt(int index, out double viewTick)
T FindAbility<T>()
int FindItemSlot(ItemId id)
T FindModifier<T>()
int FindOpenSlot(bool includeStash)
int FindOpenStashSlot()
internal void FreezeDeathRecap(int killerHeroId, long tick, bool clearRollingLog = true)
float GetAbilityDisabledRemaining(int abilityIndex, Ability activeAbility = null)
float GetChannelMultiplier(TimeChannel channel)
int GetTalentCurrency(TalentTier tier)
bool HasAbility(Ability ability)
bool HasGrailBoon(int boon)
bool HasItem(ItemId id)
bool HasTalent(int index)
float IncomingDamageMultiplierFor(Unit source, Unit sourceHero = null)
bool IsAbilityDisabled(int abilityIndex, Ability activeAbility = null)
int ItemCombatLevelBonusFor(int baseLevel)
int ItemDefenseLevelBonusFor(int baseLevel)
internal float ModifierTimeScaleFactor()
internal DashState ObtainDashForLaunch(Vector2 destination, float speed, int abilityIndex, DashParams p)
internal DashState ObtainDashForSnapshot(Vector2 destination, float speed, int abilityIndex, DashParams p, float elapsed, int hitSegment)
internal KnockbackState ObtainKnockback(Vector2 start, Vector2 end, float duration, int clockOwnerId, float elapsed = 0f, float height = 0f, int sourceAbilityIndex = -1, bool passThroughTerrain = false, byte startZone = 0, ushort startComponent = 0, bool sweepEnemies = false, bool suppressImpactCallback = false, float startHeight = 0f)
internal KnockbackState ObtainKnockbackForSnapshot(Vector2 start, Vector2 end, float duration, int clockOwnerId, float elapsed, float height, int sourceAbilityIndex, bool passThroughTerrain, byte startZone, ushort startComponent, bool sweepEnemies, bool suppressImpactCallback, float startHeight = 0f)
float OutgoingDamageMultiplierFor(Unit target)
internal float OutgoingDamageMultiplierFor(Unit target, bool isDamageOverTime, bool isItem = false)
internal void RebuildActiveItemCooldownMask()
internal void RebuildModifierCaches()
internal void RecordIncomingDamage(int attackerHeroId, DeathRecapSourceKind sourceKind, short sourceIndex, DeathRecapDamageType damageType, float dealt, float barrierAbsorbed, long tick)
internal void RefreshCooldownTimeScale()
internal float RefundBarrierDamage(float amount)
internal void RemoveBufferedOrderAt(int index)
internal Modifier RentPooledModifier(int modTypeId)
internal void ReturnPooledModifier(Modifier m)
void SetChannelMultiplier(TimeChannel channel, float multiplier)
internal void SetEffectiveTimeScale(float value)
internal void SetLoadout(string loadout)
internal void SetTalentCurrency(TalentTier tier, int value)
internal void SnapPosition(Vector2 position, long teleportTick = -1)
internal void SyncRoundRevivePending()
float TimeScaleFor(TimeChannel channel)
bool TryGetChromaticDrain(out int cutCount, out int hueMask, out float severFlash)
bool TryGetLocalDelusionIllusion(out int possessorHeroId, out byte sessionId)
bool TryGetLocalDelusionIllusion(out int possessorHeroId, out byte sessionId, out float decayRemaining, out float decayLeadTime)
bool TryGetScreenChromaticDrain(out int cutCount, out int hueMask, out float severFlash, out float screenWeight)
```

### AbilityRoles (Interfaces)
```csharp
internal interface IAllyDamageInterceptor
internal interface IAllyDamageListener
public interface IAllyGroundZoneInteractAbility
public interface IAmmoDrumAbility
internal interface IAttackClockCaptor
public interface IAttackMoveBlinkAbility
public interface IAttackMoveGroundAbility
public interface IAttackUnitShadowAbility
public interface IBarrierBreakerAbility
internal interface IBasicAttackOverride
internal interface IBasicAttackProxyAbility
public interface IBountyHunterAbility
public interface IBuildingRiftAbility
public interface IBuildingTargetAbility
public interface ICaptureZoneExcludedAbility
internal interface ICaptureZoneIsolationAbility
internal interface ICastAndItemObserver
public interface ICastsThroughControl
public interface IChargeAbility
internal interface IClashEvader
internal interface IClashOutcomeListener
public interface ICommandBookAbility
public interface IControllableCompanionAbility
internal interface IDashStopFilter
public interface IDuelReplacementMasterAbility
internal interface IDynamicTerrainAbility
internal interface IEnemyCastReactionAbility
public interface IEnemyHealInterceptorAbility
internal interface IEnemyInspectionPassive
public interface IFirstPersonAimAbility
public interface IFirstPersonModeAbility
internal interface IGlobalTimeSlowModifier
public interface IGrappleAnchorAbility
public interface IGroundZoneInteractAbility
public interface IGroundZoneRemoveAbility
internal interface IHeroKillListener
public interface IHiddenItemCastOriginAbility
internal interface IIncomingControlInterceptor
internal interface IIncomingHitInterceptor
public interface IInkDrawingAbility
public interface IItemProjectionAbility
internal interface IKillListener
public interface IKiraStandDashOwner
public interface ILocalIllusionAbility
public interface IMansionMasterExemptionAbility
internal interface IMapPropImpactListener
public interface IMasterRouteAbility
internal interface INonComboKnockbackGuardAbility
internal interface IOutgoingDamageDeferrer
public interface IOverheadChargeBarAbility
internal interface IOwnerHeroDamageListener
internal interface IParryProjectileHook
internal interface IParryRedirectAbility
public interface IPassiveStatsAbility
public interface IPerceptionModifier
public interface IPlacementLinkPreviewAbility
internal interface IPressTiming
public interface IPriorityAirPointAbility
internal interface IProjectileReflector
public interface IQteTrialAbility
public interface IRangedBasicAttackAbility
public interface IRewindableResourceAbility
internal interface IRhythmScale
public interface IRightClickToggleAbility
public interface IRoundRuleAbility
internal interface ISameTickStunGuardAbility
public interface ISandboxPresetAbility
public interface ISlotHighlightAbility
internal interface ISpatialBarrierAbility
public interface ISpecialActionAbility
public interface IStandoffDuelProvider
public interface ITargetConditionBarAbility
public interface ITargetPostureBarAbility
public interface ITeamVisionSpotsAbility
internal interface ITemporaryInventoryOrder
internal interface ITremorBurstListener
internal interface IUnbreakableAttack
public interface IUniqueResourceRefillAbility
public interface IUnitVectorTargetAbility
public interface IVectorBounceAbility
public interface IVoidTrialAbility
public interface IWallChainPreviewAbility
public interface IWorldRewindProvider
```

## Fbt.Net

### GameNet
```csharp
const float DraftHeroDuration = 30f
const float DraftMasterDuration = 45f
const string MapThemePrefKey = "Fbt.Map.FuyukiTheme"
const int MaxChatMessageLength = 180
const string PlayerNamePrefKey = "Fbt.Lobby.PlayerName"
static void ClearActiveNav(MapNavGrid nav)
static int PackDummyConfig(bool infiniteHp, bool autoFace, bool autoHeal, TrainingLevelMode combatLevel, DummyDefenseMode mode, int defenseLevel, bool sector360)
static void SetActiveNav(MapNavGrid nav)
FuyukiMapTheme ActiveMapTheme { get; }
bool CanAdjustPreviewSpeed { get; }
bool CanCommandForeignUnits { get; }
bool CanPreview { get; }
ClientPrediction Client { get; }
bool HasPendingSessionStart { get; }
bool IsHostAuthority { get; }
bool IsMultiplayerTestMode { get; }
bool IsSessionActive { get; }
bool IsSoloSandbox { get; }
IReadOnlyList<LobbySlotInfo> LobbySlots { get; }
NetworkManager Network { get; }
double PingMs { get; }
float PreviewSpeed { get; set; }
FuyukiMapTheme SelectedMapTheme { get; set; }
TrainingDummyState TestDummy { get; }
bool TestNoTimeLimit { get; set; }
bool Wtf { get; set; }
void Disconnect()
string GetPlayerNameForUnit(int unitId)
bool IsUnitDisconnected(int unitId)
bool Join(string address = "localhost")
void QueueOrder(Order order, bool continuous = false, int commandUnitId = -1)
void RequestAcknowledgeEventBriefing()
void RequestBlackMarketBid(int lotIndex, int amount)
void RequestBuyDuelBlackMarketItem(ItemId item)
void RequestBuyDuelOffer(DuelMerchantOffer offer)
void RequestBuyMasterSeal()
void RequestBuyRelic()
void RequestBuyShopItem(ItemId item)
void RequestCombineItems(int slotA, int slotB)
void RequestDiscardItem(int slot)
void RequestPickHero(string heroLoadout, bool lockIn)
void RequestPickMaster(string masterLoadout, bool lockIn)
void RequestPlaceDuelBet(int targetTeam, int amount)
void RequestPrepareCommandBook(int slotIndex, int condSlot, int effSlot, int powSlot)
void RequestRefreshMasterSeals()
void RequestRematch()
void RequestReturnToDraft()
void RequestSelectBountyTarget(int targetUnitId)
void RequestSelectCommandBookSlot(int slotIndex)
void RequestSelectMasterRoute(int routeId)
void RequestSelectRoundRule(int ruleId, int activationSeconds)
void RequestSelectTriadRole(TriadRole role)
void RequestSellItem(int slot, bool wholeStack = false)
void RequestSetMapTheme(FuyukiMapTheme theme)
void RequestSetReady(bool ready)
void RequestSetTeam(byte team)
void RequestSetTestMode(bool enabled)
void RequestSpendGrailBoon(int boon)
void RequestStartDraft()
void RequestStartImmediate()
void RequestSwapItemSlots(int fromSlot, int toSlot)
bool RequestTestAction(TestActionKind kind, int targetUnitId = -1, int arg0 = 0, int arg1 = 0, string strArg = "")
void RequestToggleAbilityMode(int abilityIndex, bool isMaster = false)
void RequestToggleMasterPassive()
void RequestTogglePause()
void RequestTransferGold(int recipientUnitId, int amount)
void RequestTransferItem(int fromSlot, int recipientUnitId, bool wholeStack = false)
void RequestTransferStash()
void RequestTriadRepair(TriadMalfunction malfunction)
void RequestUnlockTalent(int nodeIndex)
void RequestVoteSkipEventBriefing()
bool RestoreTestHeroes()
bool RunSoloTest(Action<Simulation, Unit> action)
bool RunSoloTest(Func<Simulation, Unit, bool> action)
bool SelectTestHero(int unitId)
bool SendChatMessage(string text, ChatChannel channel = ChatChannel.Team, ChatMessageKind kind = ChatMessageKind.PlayerText)
bool SendMapPing(MapPingKind kind, Vector2 simPos, int targetUnitId = -1)
bool SetTestDummyEnabled(bool enabled)
void SetTestWtf(bool enabled)
bool SpawnTestAlly(string loadout, string masterLoadout = null)
bool SpawnTestEnemy(string loadout, string masterLoadout = null)
bool StartLobbyRoom()
bool StartQuickPlay()
```

## Fbt.View

### AbilityVisual
```csharp
static readonly AbilityVisual BigPepsiCanE
static readonly AbilityVisual BigPepsiCanQ
static readonly AbilityVisual BigPepsiCanW
const string HeraclesAppearEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_fire_appereance.vpcf"
const string HeraclesDashBurstEffect = "war3mapimported/cf.mdx"
const string HeraclesDashDustEffect = "war3mapimported/dustwindfaster3.mdx"
const string HeraclesDashRingEffect = "war3mapimported/white-qiquan.mdx"
const string HeraclesDashWaveEffect = "war3mapimported/chongfeng2.mdx"
const string HeraclesDragDustEffect = "abilities/weapons/ancientprotectormissile/ancientprotectormissile.mdx"
const string HeraclesFollowupCraterEffect = "war3mapimported/fbt-dilie3.mdx"
const string HeraclesFollowupRingEffect = "war3mapimported/sprint_cast_base.mdx"
const string HeraclesHitChestEffect = "war3mapimported/qqqqq.mdx"
const string HeraclesRoarEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_roar.vpcf"
const string HeraclesSlamCrackEffect = "war3mapimported/fbt-dilie2.mdx"
const string HeraclesSlamSandyCrackEffect = "war3mapimported/chushou_by_wood_effect_earth_sandycrack_2.mdx"
const string IkkiComboRedOverlayEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_red_overlay.vpcf"
const string IkkiComboRingsEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_rings2.vpcf"
const string IkkiDProcEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring.vpcf"
const string IkkiDRingEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring_always.vpcf"
const string IkkiFBlinkRingEffect = "war3mapimported/white-qiquan.mdx"
const string IkkiFBurstBbbEffect = "war3mapimported/bbb.mdx"
const string IkkiFBurstEruptEffect = "war3mapimported/ldqs_tx.mdx"
const string IkkiFBurstWhiteEffect = "war3mapimported/tx_white2.mdx"
const string IkkiFCastHandEffect = "war3mapimported/supershinythingy.mdx"
const string IkkiFFBeamCoreEffect = "war3mapimported/zhanji-bluex-shu.mdx"
const string IkkiFFBeamFlashEffect = "war3mapimported/zhanji-blue-shu.mdx"
const string IkkiFFHitBloodEffect = "war3mapimported/bloodex2.mdx"
const string IkkiFFHitBurstEffect = "war3mapimported/kuriyamaq.mdx"
const string IkkiFFHitSlashEffect = "war3mapimported/qqqqq.mdx"
const string IkkiFFLaunchWaveEffect = "war3mapimported/chongfeng2.mdx"
const string IkkiFFSwordEffect = "particles/main/heroes/ikki/ikki_f/ikki_f_pin_rays.vpcf"
const string IkkiFHandEffect = "abilities/weapons/avengermissile/avengermissile.mdx"
const string IkkiTCastRingEffect = "war3mapimported/sprint_cast_base.mdx"
const string IkkiTCastVortexEffect = "war3mapimported/az_airfloww12.mdx"
const string IkkiTFirstHitBloodEffect = "abilities/spells/other/stampede/stampedemissiledeath.mdx"
const string IkkiTStrikeBurstEffect = "war3mapimported/tx_white1.mdx"
const string IkkiTStrikeSlashEffect = "war3mapimported/rb7 orange.mdx"
const string IlyaCastEffect = "particles/main/masters/ilyasviel/ilyasviel_f/illya_buff_v2.vpcf"
const string IlyaCompleteEffect = "particles/units/heroes/hero_obsidian_destroyer/obsidian_destroyer_loadout.vpcf"
const string KiritsuguBulletEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf"
const string KiritsuguBulletStartEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet_start.vpcf"
const string KiritsuguDashEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_dash.vpcf"
const string KiritsuguHitEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_hit_main.vpcf"
const string KiritsuguMarkEffect = "particles/main/masters/kiritsugu/kiritsugu_f/phantom_assassin_mark_overhead.vpcf"
const string LenCloneEffect = "particles/main/masters/len/len_f/len_clone.vpcf"
const string LenCrystalNovaEffect = "war3mapimported/sb.mdx"
const string LenDashEffect = "particles/main/masters/len/len_f/len_dash.vpcf"
const string LenHitImpulseEffect = "particles/main/vfx/vfx_hit_impulse.vpcf"
const string LenMirrorShatterEffect = "war3mapimported/deathanimve.mdx"
const string LenSleepBubbleEffect = "war3mapimported/tx_paomo2.mdx"
const string LenSleepCastEffect = "war3mapimported/tx_paomo2213.mdx"
const string LenSleepHitEffect = "abilities/spells/undead/sleep/sleepspecialart.mdx"
const string LenSleepMarkEffect = "abilities/spells/undead/sleep/sleeptarget.mdx"
const string LenSleepOrbEffect = "war3mapimported/tx_paomo1.mdx"
const string LenSweepEffect = "particles/main/masters/len/len_f/ursa_fury_sweep_right.vpcf"
const string ParryEffect = "particles/main/vfx/parry/parry_ember.vpcf"
const string RinShotEffect = "particles/main/masters/rin/rin_f/rin_projectile.vpcf"
const string RinShotStartEffect = "particles/main/masters/rin/rin_f/rin_projectile_start.vpcf"
const string RinStoneEffect = "particles/main/masters/rin/rin_f/rin_explosion_explode_cracker_intact.vpcf"
const string SealDEffect = "particles/valve/abaddon/abaddon_death_coil_explosion.vpcf"
const string SealEBurstLevelUpEffect = "war3mapimported/[spell]levelaup.mdx"
const string SealEBurstPortalEffect = "war3mapimported/[spell]townportal2.mdx"
const string SealEBurstRingEffect = "war3mapimported/[spell]robinwolveshunting.mdx"
const string SealEBurstShockEffect = "war3mapimported/afb_satomirentaro_kuding.mdx"
const string SealEEffect = "particles/main/masters/e_seal_release.vpcf"
const string SealEHitChestEffect = "war3mapimported/qqqqqr.mdx"
const string SealQPreviewEffect = "particles/main/masters/q_seal_fadein.vpcf"
const string SealQWEffect = "particles/main/masters/q_w_seal.vpcf"
const string SealWArriveEffect = "war3mapimported/funengfuhuo.mdx"
const string SealWDepartEffect = "war3mapimported/huifuhudun_shousun.mdx"
const string ShiroAvalonActivateEffect = "war3mapimported/vespa_hwando_d_spin_yellow.mdx"
const string ShiroAvalonSphereEffect = "particles/custom/vespa/zlodemon/immunity_sphere_buff_red.vpcf"
const string ShiroAzothCutEffect = "war3mapimported/zhanji-blue-shu.mdx"
const string ShiroAzothDispelEffect = "particles/main/masters/e_seal_release.vpcf"
const string ShiroAzothShatterEffect = "war3mapimported/huifuhudun_shousun.mdx"
const string ShiroCaliburnBurstEffect = "war3mapimported/vespa_f_strike_yellow.mdx"
const string ShiroCaliburnCracksEffect = "particles/custom/vespa/units/heroes/hero_elder_titan/elder_titan_echo_stomp_cracks.vpcf"
const string ShiroCaliburnImpactEffect = "war3mapimported/vespa_thrust_impact_yellow.mdx"
const string ShiroCaliburnTremorEffect = "war3mapimported/vespa_tremor_burst_yellow.mdx"
const string ShiroCaliburnWaveEffect = "war3mapimported/vespa_hwando_slash_wave.mdx"
const string ShiroCastEffect = "particles/main/masters/shiro/shiro_f/shirou_f_main.vpcf"
const string ShiroNineLivesDashEffect = "war3mapimported/li_shuwen_q_dash.mdx"
const string ShiroNineLivesFinisherBurstEffect = "war3mapimported/kuriyamaq.mdx"
const string ShiroNineLivesFinisherCrackEffect = "war3mapimported/fbt-dilie2.mdx"
const string ShiroNineLivesFinisherRingEffect = "war3mapimported/white-qiquan.mdx"
const string ShiroNineLivesSlashEffect = "war3mapimported/vespa_white_dash_slash.mdx"
const string StunEffect = "particles/main/vfx/vfx_stun.vpcf"
static AbilityVisual BoostOf(Unit unit)
static AbilityVisual For(Ability ability, bool boosted = false)
static AbilityVisual For(Ability ability, Unit caster, bool isOwnerViewer = true)
static AbilityVisual ForSlot(Simulation world, Unit unit, int index, out Ability shown, bool isOwnerViewer = true)
Texture2D IconTexture { get; }
string GetDescription(Ability ability, Unit caster)
string GetDescription(Ability ability, Simulation world, Unit caster, bool isOwnerViewer = true)
```

### BaseZoneView
```csharp
internal static void BuildBoundedFieldMeshes(MapNavGrid nav, Vector2 centerSim, float radiusSim, float wallHeightM, Mesh groundMesh, Mesh wallMesh)
internal static MeshRenderer ConfigureSharedRenderer(MeshRenderer mr, Material mat)
internal static void Dispose()
internal static void HideAll()
internal static bool TryGetSharedMaterials(out Material ground, out Material barrier)
internal static void Update(Simulation world, Unit ownUnit, UnitViews views, bool active, float dt)
```

### DescriptionBlocks
```csharp
const string ColorAccent = "#FFE08A"
const string ColorControl = "#F5B971"
const string ColorGuard = "#7DE2B8"
const string ColorMagical = "#7EC8FF"
const string ColorMuted = "#95A2B8"
const string ColorPure = "#FFD86E"
const string ColorValue = "#F6F9FF"
static string Accent(string text)
static string AppendHint(string existing, string hint)
static VisualElement Build(string text, bool compact = false)
static DescriptionBlocks.Builder Create()
static string Ctrl(string text)
static string Damage(float computed, string formula, bool isPure)
static string DamageRange(float minComputed, float maxComputed, string formula, bool isPure)
static VisualElement EnsureStructuredHost(VisualElement container, string name = "tooltip-structured-body")
static string Guard(string text)
static bool IsStructured(string text)
static string Muted(string text)
static string Num(float value, string fmt = "0.##")
static void Populate(VisualElement root, string text, bool compact = false)
static void PopulateHost(VisualElement structuredHost, Label plainBody, string text, bool compact = false)
static string Sec(float seconds, string fmt = "0.##")
static string Val(string text)
```

### DuelTopBar
```csharp
void Update(Simulation world, Simulation remote, Unit own, Unit commandHero = null)
```

### FogOfWarView
```csharp
internal static void Clear()
internal static void Dispose()
internal static void SampleMinimapRect(Rect mapBounds, int width, int height, byte[] rgbaOut)
internal static float SampleSmoothVisibility(Vector2 simPos)
internal static bool TrySampleSimPointVisible(Vector2 simPos, out bool visible, int expectedTeam = -1)
internal static void Update(Simulation world, Unit ownUnit, UnitViews views = null, bool active = true)
```

### FollowCamera
```csharp
static void Shake(float magnitude, float seconds)
void CenterOn(Vector3 worldPos)
```

### FuyukiWinterTheme
```csharp
static bool IsActive { get; }
static void ApplyEditModePreview(MapWorld map, MapSky sky, bool winterEnabled)
static void ConfigureMinimapBakeCamera(Camera cam)
static void Dispose()
static void PreviewSnowfallAtCamera(Camera cam, MapWorld map)
static void Sync(MapWorld map, MapSky sky, bool winterEnabled, float dt, bool allowSnowParticles = true)
```

### GameCursor
```csharp
const int CopySpacing = 64
const int Size = 32
internal static void Apply(CursorState state)
internal static void ApplyCopies(CursorIllusions layout)
internal static Texture2D GetTexture(CursorState state)
internal static void Reset()
internal static CursorState ResolveState(bool overWorld, bool lobbyBlocking, bool attackArmed, bool abilityOrItemArmed, bool hasHoveredUnit, bool hoveredIsEnemy)
```

### GameSettings
```csharp
const float BaseFirstPersonSensitivity = 0.145f
static readonly InputBind DefaultAttackMoveBind
static readonly InputBind DefaultCameraCenterBind
static readonly InputBind DefaultCameraToggleBind
static readonly InputBind DefaultDrawStoryBind
const int DefaultEdgePanWidth = 20
static readonly InputBind[] DefaultFirstPersonBinds
const int DefaultFirstPersonSensitivity = 100
static readonly InputBind[] DefaultItemBinds
static readonly InputBind DefaultMatchMenuBind
static readonly InputBind DefaultPauseMatchBind
static readonly InputBind DefaultPingBind
static readonly InputBind DefaultQuickBuyBind
static readonly InputBind DefaultRemovePortalBind
static readonly InputBind DefaultScoreboardBind
static readonly InputBind DefaultSelectHeroBind
static readonly InputBind DefaultSelectMasterBind
static readonly InputBind DefaultSelfCastBind
static readonly InputBind DefaultSeveredHandBind
static readonly InputBind DefaultShopBind
static readonly InputBind[] DefaultSlotBinds
static readonly Key[] DefaultSlotKeys
static readonly InputBind DefaultStickyBuy2Bind
static readonly InputBind DefaultStickyBuy3Bind
static readonly InputBind DefaultStickyBuyBind
static readonly InputBind DefaultStopBind
static readonly InputBind DefaultSwitchControlBind
static readonly int FirstPersonBindCount
static readonly int[] FpsLimitChoices
const int ItemSlotCount = 6
const int MaxCameraDistance = 200
const int MaxEdgeWidth = 40
const int MaxFirstPersonSensitivity = 300
const int MaxFreeCameraSpeed = 6000
const int MaxRenderScale = 100
const int MaxUiScale = 150
const int MinCameraDistance = 15
const int MinEdgeWidth = 2
const int MinFirstPersonSensitivity = 20
const int MinFreeCameraSpeed = 1000
const int MinRenderScale = 50
const int MinUiScale = 70
const int ShopPinnedSlotCount = 3
const int SlotCount = 8
const int ThemeDefaultColorRgb = -1
static GameSettings Current { get; }
static int ColorToRgb(Color c)
static string FormatHexRgb(int rgb)
static string FormatKey(Key key)
static string GetActionLabel(ActionBinding action)
static string GetFirstPersonLabel(FirstPersonBinding binding)
static string GetItemSlotLabel(int slot)
static string GetSlotLabel(int slot)
static ActionBinding GetStickyBuyAction(int slot)
static bool IsBindableKey(Key key)
static bool IsFirstPersonBindableKey(Key key)
static bool IsSelfCastBindableKey(Key key)
static bool TryParseHexRgb(string text, out int rgb)
int AllyHealthBarColorRgb { get; set; }
bool AllyHealthBarMatchesOwn { get; set; }
int AntiAliasing { get; set; }
bool AoeOnAim { get; set; }
CastMode AttackMoveCastMode { get; set; }
bool AudioInBackground { get; set; }
bool AutoRepeatRightMouse { get; set; }
int CameraDistancePercent { get; set; }
bool CameraLock { get; set; }
bool CameraShake { get; set; }
int CameraSmoothPercent { get; set; }
float CameraSmoothTime { get; }
bool CancelActionOnlyWithStop { get; set; }
CastMode DefaultCastMode { get; set; }
FullScreenMode DisplayMode { get; set; }
bool EdgePan { get; set; }
int EdgePanWidth { get; set; }
int EnemyHealthBarColorRgb { get; set; }
FirstPersonGloveSkin FirstPersonGloveSkin { get; set; }
bool FirstPersonJumpSound { get; set; }
FirstPersonKnifeStyle FirstPersonKnife { get; set; }
FirstPersonKnifeSkin FirstPersonKnifeSkin { get; set; }
bool FirstPersonMaster { get; set; }
bool FirstPersonMinimapBottom { get; set; }
float FirstPersonMouseSensitivity { get; }
FirstPersonReticleStyle FirstPersonReticle { get; set; }
bool FirstPersonReticleTelemetry { get; set; }
int FirstPersonSensitivityPercent { get; set; }
int FpsLimit { get; set; }
int FreeCameraSpeed { get; set; }
bool GroundTrackInteractByAttackClick { get; set; }
bool GroundZoneInteractByAttackClick { get; set; }
int HealthBarPaletteVersion { get; }
bool HoldChargeRelease { get; set; }
bool HoverHighlight { get; set; }
float InterfaceVolume { get; }
int InterfaceVolumePercent { get; set; }
bool LockCommandBookWhenFull { get; set; }
float MasterVolume { get; }
int MasterVolumePercent { get; set; }
int MaxVfxLights { get; }
bool MusicEnabled { get; set; }
bool MusicRepeat { get; set; }
bool MusicShuffle { get; set; }
float MusicVolume { get; }
int MusicVolumePercent { get; set; }
int OwnHealthBarColorRgb { get; set; }
bool PostProcessing { get; set; }
bool RangeOnAim { get; set; }
bool RangeOnHover { get; set; }
float RenderScale { get; }
int RenderScalePercent { get; set; }
int ResolutionHeight { get; set; }
int ResolutionWidth { get; set; }
bool RightClickCancelsAim { get; set; }
bool SelectionRings { get; set; }
float SfxVolume { get; }
int SfxVolumePercent { get; set; }
int ShadowQuality { get; set; }
string ShopPinnedItemsRaw { get; set; }
bool ShopQuickBuyCollapsed { get; set; }
bool ShowBarNumbers { get; set; }
bool ShowCombatText { get; set; }
bool ShowControlsHint { get; set; }
bool ShowHealthBars { get; set; }
bool ShowPerformanceStats { get; set; }
bool ShowShopPinned { get; set; }
bool ShowShopQuickBuy { get; set; }
Key[] SlotKeys { get; }
bool Ssao { get; set; }
int TextureQuality { get; set; }
bool UiClicksEnabled { get; set; }
float UiScale { get; }
int UiScalePercent { get; set; }
HudVisualStyle UiStyle { get; set; }
bool VSync { get; set; }
int VfxLightingQuality { get; set; }
bool WheelCameraZoom { get; set; }
void ApplyAudio(bool appFocused = true)
void ApplyGraphicsPreset(int preset)
void ApplyVideo(Camera cam, bool applyResolution = false)
InputBind GetActionBind(ActionBinding action)
CastMode GetEffectiveAttackMoveCastMode()
int GetEffectiveHealthBarColorRgb(HealthBarTeam team)
CastMode GetEffectiveItemCastMode(int slot)
CastMode GetEffectiveSlotCastMode(int slot)
InputBind GetFirstPersonBind(FirstPersonBinding binding)
InputBind GetFirstPersonBindForAbilitySlot(int slot)
int GetHealthBarColorRgb(HealthBarTeam team)
InputBind GetItemBind(int slot)
CastMode GetRawItemCastMode(int slot)
CastMode GetRawSlotCastMode(int slot)
InputBind GetSlotBind(int slot)
Key GetSlotKey(int slot)
bool HasExactBindPress(Keyboard kb, Mouse mouse)
bool IsBindPressed(InputBind bind, Keyboard kb, Mouse mouse)
bool IsSelfCastActiveFor(InputBind triggerBind, Keyboard kb, Mouse mouse)
bool IsSelfCastHeld(Keyboard kb, Mouse mouse)
void Load()
bool RebindAction(ActionBinding action, Key key)
bool RebindSlot(int slot, Key key)
void ResetTab(string tabId)
void ResetToDefaults()
int ResolveGraphicsPreset()
Color ResolveHealthBarColor(HealthBarTeam team)
void Save()
string SetActionBind(ActionBinding action, InputBind bind)
void SetCastMode(int slot, CastMode mode)
string SetFirstPersonBind(FirstPersonBinding binding, InputBind bind)
void SetHealthBarColorRgb(HealthBarTeam team, int rgb)
string SetItemBind(int slot, InputBind bind)
void SetItemCastMode(int slot, CastMode mode)
string SetSlotBind(int slot, InputBind bind)
```

### HeroVisual
```csharp
static HeroVisual For(string loadout)
static HeroVisual For(Unit unit, bool isOwnerViewer = true)
static HeroVisual For(string loadout, Simulation world)
static HeroVisual For(Unit unit, Simulation world, bool isOwnerViewer = true)
Texture2D GlitchPortraitTexture { get; }
Texture2D PortraitTexture { get; }
Texture2D TopBannerTexture { get; }
```

### HudAssets
```csharp
static FontAsset LoadSerifFont()
static Texture2D LoadTexture(string resourcePath)
static Texture2D LoadTextureFallback(string primaryPath, string fallbackPath)
```

### HudChrome
```csharp
static Camera MainCamera { get; }
static Label AddLabel(VisualElement parent, string text, float size, Color color, bool bold = false, bool center = false, float spacing = 0f)
static void AllowModifierClicks(Button button)
static void AllowModifierClicks(VisualElement root)
static void AllowModifierClicksOnAncestorButton(VisualElement target)
static VisualElement AttachSocketOverlay(VisualElement slotHost)
static void Border(VisualElement el, float w, Color c, float r = 0f)
static void BorderColor(VisualElement el, Color c)
static VisualElement El(string name = null, bool ignorePick = true)
static Texture2D GetSlotSealedFlyerFrameTexture()
static Texture2D GetSlotSealedOverlayTexture()
static Label Lbl(string text = "", float size = 12f, Color color = default, FontStyle fontStyle = FontStyle.Normal, bool ignorePick = true)
static void MountInHudRoot(VisualElement root, VisualElement overlay, string anchorBefore = "settings-overlay", string fallbackAnchorBefore = "menu")
static void Pad(VisualElement el, float v, float h)
static void Radius(VisualElement el, float r)
static Unit ResolveDrawnUnit(Simulation world, Simulation remote, Unit own, Unit predicted, out Simulation drawnSim)
static void ResolveTeamRelation(Unit unit, Unit own, out bool isAlly, out bool isTeamColorMode)
static VisualElement Row()
static void SetClass(VisualElement el, string className, bool enabled)
static void SetDisplay(VisualElement el, DisplayStyle next)
static void SetDisplay(VisualElement el, bool visible)
static void SetVisibility(VisualElement el, Visibility next)
static T StyleBox<T>(T el, float padV, float padH, Color bg, Color border, float radius)
static bool TryWorldToLocal(VisualElement target, Camera cam, Vector3 worldPos, out Vector2 localPoint)
static bool TryWorldToPanel(IPanel panel, Camera cam, Vector3 worldPos, out Vector2 panelPoint)
```

### HudFormat
```csharp
static string AttackMoveHint()
static string CooldownTimer(float seconds)
static string Gold(int amount)
static string Int(int value)
static string Tenth(float seconds)
static string TenthSec(float seconds)
static string WholeSec(int seconds)
```

### HudMinimap
```csharp
const float AspectRatio = 1.829f
const float ZonePad = 150f
internal static Rect ComputeZoneRect(Rect rawWalk)
internal static string ResolveZoneForPoint(Vector2 simPt, IReadOnlyDictionary<string, Rect> extraZoneBounds, bool duelArenaOnly, bool hasDuelArenaOnly)
internal static Vector2 ToSource(Vector2 viewPoint, Rect mapBounds, Vector2 viewSize)
internal static Vector2 ToView(Vector2 simPos, Rect mapBounds, Vector2 viewSize)
VisualElement Root { get; }
void Dispose()
internal void SetPingController(MapPingController controller)
internal bool TryScreenToSimPos(Vector2 screenPos, out Vector2 simPos)
void Update(Simulation world, Simulation remote, Unit own, bool visible)
```

### HudModifiers
```csharp
internal static void AddLiShuwenRVisionBuff(List<HudBuffInfo> results, LiShuwenRVisionModifier vision, bool includeTooltipText)
static void Collect(Simulation world, Unit unit, List<HudBuffInfo> results, bool includeTooltipText = true, Unit viewer = null)
internal static void GetOverheadStacks(Unit unit, Unit viewer, out int tremorStacks, out Texture2D tremorIcon, out int bleedStacks, out Texture2D bleedIcon, out int burnStacks, out Texture2D burnIcon, out int shredStacks, out Texture2D shredIcon)
internal static bool TryGetOverheadRippedPages(Unit unit, Unit viewer, out int stacks, out int maxStacks, out Texture2D icon, out int tier)
internal static bool TryGetPersonalMark(Unit target, Unit viewer, out int stacks, out int required, out float remaining, out float duration)
internal static bool TryGetTargetBlinkCooldown(Unit target, Unit viewer, Unit controlled, Simulation world, out float remaining, out float duration, out bool ready, out Texture2D icon)
internal static bool TryGetTeamHostIcon(Unit unit, Unit viewer, out Texture2D icon, out float remaining, out float duration)
```

### IHudModal
```csharp
bool IsOpen { get; }
void Close()
```

### ItemVisual
```csharp
const string DoomShroomBoomMdx = "war3mapimported/az_wsy_misslie.mdx"
const string DoomShroomMdx = "war3mapimported/doomshroom.mdx"
static readonly string[] Effects
const string HitogamiRatBlastMdx = "abilities/spells/other/acidbomb/bottleimpact.mdx"
const string HitogamiRatMdx = "units/critters/rat/rat.mdx"
const string HitogamiRatPoisonMdx = "abilities/spells/undead/plaguecloud/plaguecloudcaster.mdx"
const string KaleidoscopeArriveMdx = "file00005387.mdx"
const string KaleidoscopeDepartMdx = "file00005388.mdx"
const string NanatsuyoruCutMdx = "war3mapimported/re2.mdx"
const string NanatsuyoruSliceSfx = "TohnoShiki/YY-GQG"
const string SquashCrackMdx = "war3mapimported/fbt-dilie2.mdx"
const string SquashDustMdx = "war3mapimported/fuzzystomp.mdx"
static Texture2D RelicTokenIcon { get; }
static string DescribeItem(ItemId id, Simulation world, Unit hero)
static string GrailBoonDescription(int boon)
static Texture2D GrailBoonIcon(int boon)
static string GrailBoonTitle(int boon)
static Texture2D IconOf(ItemId id)
static string TitleOf(ItemId id)
```

### MapSky
```csharp
const float ArenaLightMarginUnits = 650f
static readonly string[] RoundOrder
static string PresetForRound(int roundNumber)
MapSkyPreset[] Presets { get; }
bool WinterMode { get; }
void Apply(string presetName, float seconds = 2f)
void ApplyImmediate(MapSkyPreset preset)
void CollectReferences()
void Configure(Light sunLight, MapSkyPreset[] skyPresets, MapSky.GlowEntry[] nightGlowEntries, string startPreset = "day")
void SetNightLampScale(float scale, float seconds = 1.5f)
void SetWinterMode(bool winter, float transitionSeconds = 0.65f)
```

### MapWorld
```csharp
const string ArenaZone = "arena"
const float CityOccluderMarginUnits = 500f
static readonly Rect DuelArenaOnlyWalkBounds
const string DuelZone = "duel"
static readonly Rect DuelZoneBounds
static readonly Rect DuelZoneWalkBounds
const float FadeHoldSeconds = 0.12f
const float FadeInSpeed = 5.5f
const float FadeOutSpeed = 10f
const float FadedAlpha = 0.22f
const string MansionZone = "mansion"
static readonly Rect MansionZoneBounds
static readonly Rect MansionZoneWalkBounds
const float MinOccluderHeightMeters = 2.2f
const float OccluderCheckInterval = 0.033f
const float OccluderPadMeters = 0.12f
const float RayMaxUnits = 12000f
const float RaySkySkipCeilingUnits = 950f
const float RayStepUnits = 24f
const string SnowZone = "snow"
static readonly Rect SnowZoneBounds
static readonly Rect SnowZoneWalkBounds
const float ViewInsetBottom = 260f
const float ViewInsetSide = 420f
const float ViewInsetTop = 300f
const float ViewSoft = 320f
const string VoidZone = "void"
static readonly Rect VoidZoneWalkBounds
static Rect SnowZoneBoundsOf(int slot)
static Rect SnowZoneWalkBoundsOf(int slot)
static string ZoneNameForId(byte zoneId)
Transform ArenaBase { get; }
Transform CityDress { get; }
MapMetadata Metadata { get; }
MapNavGrid Nav { get; }
TextAsset NavAsset { get; set; }
Transform OutskirtsPort { get; }
Transform Relief { get; }
Transform River { get; }
int ShownSnowSlot { get; }
string ShownZone { get; }
Transform SpawnsRoot { get; }
Transform StreetLamps { get; }
Transform Trees { get; }
Transform ZonesExtra { get; }
Vector3 ClampFocus(Vector3 focusWorld)
void Configure(TextAsset navBytes, MapMetadata meta, Transform arenaBaseRoot, Transform reliefRoot, Transform riverRoot, Transform cityDressRoot, Transform treesRoot, Transform outskirtsPortRoot, Transform zonesExtraRoot, Transform streetLampsRoot, Transform spawns)
Renderer[] GetBuildingRenderers(int buildingId)
float GroundHeightSim(float simX, float simY)
float GroundHeightWorld(float worldX, float worldZ)
bool IsBuildingRoofPerchable(int buildingId)
bool RayGround(Ray ray, out Vector2 simPoint)
bool RayGroundOrWall(Ray ray, float maxSimRange, out Vector2 simPoint, float wallBackoffSim = 24f)
void ReloadNav()
void ShowZone(string zoneName, int snowSlot = 0)
void ShowZoneForSimPoint(Vector2 sim)
void ShowZoneForWorld(Vector3 worldPos)
Vector3 SoftenFocus(Vector3 focusWorld)
bool TryGetBuildingBounds(int buildingId, out Bounds bounds)
bool TryGetBuildingRoofHeightUnits(int buildingId, out float roofHeightUnits)
bool TryGetSpawn(int team, int slotIndex, out Vector2 simPos)
bool TryGetTeamSpawnCenter(int team, out Vector2 center)
bool TryPickBuilding(Ray ray, Vector2 groundSim, out int buildingId, out Renderer[] renderers)
bool TryRayObstacle(Ray ray, Vector3 casterWorld, float maxRangeMeters, out Vector3 worldHit, out Vector3 worldNormal)
bool TryRayObstacleWithSnap(Ray ray, Vector3 casterWorld, float maxRangeMeters, out Vector3 worldHit, out Vector3 worldNormal)
bool TrySampleBuildingSurface(int buildingId, Vector2 originSim, Vector2 clickSim, float maxRange, bool forceWallCling, out BuildingSurfaceSample sample, Ray? pickRay = null)
bool TrySampleVisualGroundY(float worldX, float worldZ, float navHintY, out float hitY)
bool TryValidateFlatWallFace(Vector3 approxHit, Vector3 approxOutNormal, float groundY, float halfWidthMeters, out Vector3 snappedHit, out Vector3 snappedNormal)
void UpdateView(Vector3 camPos, Vector3 watchedWorld, bool hasHero, float dt)
```

### MatchMenu
```csharp
void RefreshKeyLabels()
void Show(bool show)
void Update(bool hideToggle = false)
```

### MeshClusterUtils
```csharp
static List<ValueTuple<Bounds, int>> ClusterMeshIslands(MeshFilter mf, Mesh mesh, Vector3[] verts, float clusterDistMeters)
static List<ValueTuple<Bounds, int>> ClusterMeshIslands(MeshFilter mf, Mesh mesh, Vector3[] verts, float clusterDistMeters, out Vector3[] worldVerts, out int[][] subTris, out int[] vertIsland, out int[] islandCluster)
```

### PlayerInput
```csharp
static Key[] SlotKeys { get; }
int ActiveStoryBrush { get; }
int ArmedItemSlot { get; }
int ArmedSlot { get; }
bool CanCommandInspected { get; }
int CommandHeroId { get; }
bool ControllingCompanion { get; }
bool ControllingMaster { get; }
int FirstPersonLockedTargetId { get; }
bool FirstPersonLockedTargetInItemRange { get; }
float FirstPersonLockedTargetMaxRange { get; }
bool HasStoryCursorPos { get; }
int InspectedUnitId { get; }
bool IsAttackArmed { get; }
bool IsCommandingCompanion { get; }
bool IsCommandingMaster { get; }
bool IsStoryDrawingActive { get; }
Vector2 StoryCursorSimPos { get; }
bool CancelStoryDrawingMode()
void InspectUnit(int unitId)
void OnControlledHeroSwitched()
void QueueCommandOrder(Order order, bool continuous = false)
void SetControllingCompanion(bool value)
void SetControllingMaster(bool value)
void ToggleMasterControl()
bool TryClearInspect()
```

### PredictedEventFilter
```csharp
internal static bool IsTracked(SimEventKind kind)
void BeginFrame(IReadOnlyList<SimEvent> events, long worldTick, int unitId)
void MarkSeen(IReadOnlyList<SimEvent> events, long worldTick, int unitId)
bool TryConsume(in SimEvent ev)
```

### RasterEmblemCompositor
```csharp
static int DecodePartId(byte r)
void ComputeBounds(float stageW, float stageH, out float width, out float height, out float left, out float top, out float unit)
void Dispose()
bool EnsureAssets()
int HitTestPixel(Vector2 normalizedPos, byte rimAuraMin = 180)
bool TryBuildBackdrop(Rect rect, ushort mask, ushort availMask, int hoveredNodeIndex, int rejectedNodeIndex, out Texture2D texture, out Rect bounds)
```

### ScoreboardPanel
```csharp
internal bool IsBannerActive { get; }
bool IsOpen { get; }
void AttachVictoryActions(VisualElement root)
bool Close()
void SetDrawerOpen(bool open)
void SetFirstPersonHud(bool fpMode)
void SetMinimalHud(bool minimal)
void SetSuppressWorldChrome(bool suppress)
void Toggle()
void Update(Simulation world, Simulation remote, Unit own, Keyboard kb, Mouse mouse, bool lobbyBlocking, out bool consumedWheel, Unit commandHero = null)
```

### UnitBars
```csharp
void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views)
```

### UnitViews
```csharp
const float RunThreshold = 0.3f
const float Wc3ChestEffectScale = 1.6f
internal static AudioSource AddAudioSource(GameObject host, bool spatial, float minDist = 12f, float maxDist = 95f, int priority = 64)
internal static void BindParticleModel(VfxPlayer.Effect effect, UnitViews.Entry entry)
internal static void ClearActionClip(UnitViews.Entry e)
internal static AudioSource ConfigureAudioSource(AudioSource source, bool spatial, float minDist = 12f, float maxDist = 95f, int priority = -1)
internal static bool ConsumeBasicAttackLanded(Unit unit, bool rollbackEvents, ref float prevAttackCd, ref long seenAttackLandTick)
internal static bool ConsumePredictedTick(long tick, bool usePredicted, ref long seen, int shiftWindowTicks = 6)
internal static GameObject CreateAlignedHarpoon(GameObject prefab, Transform parent, int unitId, List<Material> ownedMaterials = null, bool applyNightGlow = true)
internal static float EvaluateHostileAllyRedFlicker(float time, int unitId, float strength01)
internal static float EvaluateOrderFlash(float elapsed, float duration, out float scaleBoost)
internal static void EvaluateProjectileSlopeLookAhead(Vector2 simPos, Vector2 dir, float speed, Func<float, float, float> simGroundSampler, out float groundH, out Vector2 targetSim, out float targetGroundH, out float slopeScale, float maxScale = 3f)
internal static bool ExtractSeveredHeadMeshes(Renderer[] renderers, Transform headBone, out Vector3 pivotWorld, List<ValueTuple<Mesh, Material[]>> results)
internal static Vector3 HitPos(UnitViews.Entry e, float fallbackHeight = 0.9f)
internal static bool IsUnitVisibleInView(Simulation drawnSim, Unit drawn, Unit viewer)
internal static bool IsUnitVisibleInView(Simulation world, Unit predicted, Unit drawn, Unit viewer)
internal static AudioClip LoadClip(string name, bool defaultIkkiFolder = false)
internal static float MeasureSideCameraNavClearance(MapNavGrid nav, Vector2 origin, Vector3 dir3, float maxDist)
internal static float Median5(float a, float b, float c, float d, float e)
internal static bool NeedsHeroSnapTurn(Unit unit)
internal static void PauseSource(AudioSource src, bool paused)
internal static Color PerceptionCircleColor(int seed, int unitId)
internal static string PickRandomNoRepeat(string[] pool, ref int lastIdx)
internal static void PlayActionClipAt(UnitViews.Entry e, Unit unit, string clip, float startSec, float duration, float rate, float playOutRate, bool ignoresStun = false, bool ignoresInterrupt = false, float fade = 0f)
internal static bool PlayFromStart(UnitViews.Entry e, string clip, float speed, float unitTimeScale = 1f, float fadeOverride = -1f)
internal static void PlayOneShotOn(AudioSource source, string clipPath)
internal static bool PlayOut(UnitViews.Entry e, Unit unit)
internal static void PlaySound(UnitViews.Entry entry, string name, float volumeScale = 1f)
internal static Transform ResolveHeadBone(Transform root, string loadout)
internal static string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
internal static string ResolveWalkClip(Unit unit, Animation anim, out float speedMult)
internal static string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
internal static void SampleClipAt(UnitViews.Entry e, string clipName, float timeSec)
internal static float SampleGroundY(Vector2 simPos, Vector2 dir)
internal static float SampleGroundY(Vector2 simPos, Vector2 dir, Func<float, float, float> sampler)
internal static void SyncDeathAnimation(Animation anim, Bodygroups bodygroups, ClipFades fades, ref string currentClip, ref float deathElapsed, bool dead, bool stopPlayback, bool wasResync, bool worldPaused, float dt, float rate)
internal static bool SyncLoopEffect(ref VfxPlayer.Effect fx, bool active, string path, int clockUnitId, Vector3 pos, Quaternion rot, bool destroyOnEnd = false, Action<VfxPlayer.Effect> onSpawn = null)
internal static bool TryConsumePredictedCastStart(IReadOnlyList<SimEvent> events, int index, int unitId, ref int seenCastSeq)
internal static bool TryGetLocalHostileDisguise(Unit ownUnit, Unit targetUnit, out float silhouetteFlicker01)
internal Unit ActiveOwnUnit { get; }
internal Simulation ActiveWorld { get; }
internal Transform DuelistFocusTransform { get; }
bool HasWorld { get; }
internal PlayerInput Input { get; }
internal bool IsFirstPersonInspecting { get; }
internal bool IsOtherComboMusicActive { get; }
internal int LocalOwnTeam { get; }
internal int LocalOwnUnitId { get; }
double RemoteDelayMs { get; }
internal float RhythmSubTicks { get; }
internal UnitViews.SideComboCamera SideCamera { get; }
internal void AddCallout(int unitId, Vector3 worldPosition, CombatCalloutKind kind)
internal void ApplyFlightZoomBoost(float boost)
internal void ApplyUnitAlpha(UnitViews.Entry e, float alpha, Color tint, bool stealth = false, bool chameleon = false, float corruption = 0f, Vector4 chromaticSever = default)
internal bool CancelFirstPersonInspectWithReload(Unit unit)
internal void ClearHoveredUnit()
internal void ClearPreviewActorFx()
void ConsumeCallouts(List<CombatCallout> target)
Transform Drawn(int unitId, out bool hidden)
internal GameObject GetPreviewPrefab(string loadout)
internal GameObject GetUnitModelPrefab(int unitId)
internal void HideCinematicChromeFor(int unitId, bool hideBar = true, bool hideOutline = true)
internal void HideCinematicMeshFor(int unitId)
internal bool IsCinematicMeshHidden(int unitId)
internal bool IsMatchCameraEligibleForCinematic()
internal bool IsOverheadBarHidden(int unitId)
internal bool IsPointVisible(Vector2 simPos)
internal void PlayFirstPersonKnifeCombatSwing(Unit unit, bool heavy, bool backstab = false)
internal void PlayPositionalSound(string clipPath, Vector3 position, float unitTimeScale = 1f, int unitId = -1, float volumeScale = 1f, float minDist = 12f, float maxDist = 95f, bool spatial = true, bool bypassEnvironmentMuffle = false, float pitchScale = 1f)
internal int PrewarmAfterimageSlots(GameObject prefab, int count, int maxPerStep = 2147483647)
internal void PushAoeZoneDecal(Vector3 groundCenter, float simRadius, Color baseTint, Color glowTint, float yawDeg = 0f, bool dashed = false, float height = 3.2f)
internal void PushGroundConeDecal(Vector3 groundCenter, float simRadius, float coneAngleDeg, float yawDeg, Color baseTint, Color glowTint, float height = 3.2f)
internal void QueueCinematicScreenFx(IReadOnlyList<Renderer> maskRenderers, float impactIntensity, float impactInvert, float gradeTint, float vignette, float flash, float bgDark, float embers, float inkExplosionAge, float phase, bool coolPalette = false)
internal void QueueGroundDecal(HoverOutlineRenderFeature.GroundDecalEntry entry)
internal void QueueSideComboCamera(in UnitViews.SideComboCamera cam)
internal void QueueSideComboCamera(Vector3 camPos, Vector3 lookTarget, float smoothRate)
internal void RequestHeroStencilMask()
internal Unit ResolveDrawnUnit(int unitId)
internal GameObject ResolveHeroPrefab(string loadout)
internal GameObject ResolveHeroPrefabForCinematic(string loadout)
internal GameObject ResolveVoidShikiModel()
internal void SetAmbientMinimapGhost(bool active, Vector2 simPos)
internal void SetAmbientWorldLinesPulse(float pulse01)
internal void SetFirstPersonCamera(in UnitViews.FirstPersonCameraState state, int hiddenUnitId = -1)
internal void SetFirstPersonInspectHeld(bool held)
internal void SetGameplayCameraTilt(in UnitViews.GameplayCameraTiltState state)
internal void SetHoveredRenderers(Renderer[] renderers, Color outlineColor)
internal void SetHoveredUnit(int unitId, Color outlineColor)
internal void SetPreviewActorFx(string loadout, GameObject actor, Animation anim, AnimationClip clip)
internal bool ShouldSuppressGlobalComboCue(Unit caster, bool hidden)
internal void Spawn(UnitViews.Entry e, Unit unit, string path, bool follow, Action<VfxPlayer.Effect, Unit> setControlPoints, float ahead = 0f)
internal void SpawnAfterimage(GameObject prefab, Vector3 position, Quaternion rotation, string clipName, float clipTime, int entryIndex = -1, float unitTimeScale = 1f, float animRate = -1f, float freezeDuration = 0.1f, float startAlpha = 0.72f, float fadeDelay = 0f, float fadeDuration = 0.95f, Color? tint = null, bool hideHarpoon = false, Color? glow = null)
internal VfxPlayer.Effect SpawnTimed(string path, Unit owner, int targetId, Transform attachment, float seconds, Vector3 position, Quaternion rotation, bool boneAttachment = false, bool destroyImmediate = false, bool positionOnly = false, bool followDashClock = false, float clockMultiplier = 1f)
internal VfxPlayer.Effect SpawnWc3ChestEffect(string effectPath, Unit caster, int victimId, float duration, float scale = 1.6f, bool destroyImmediate = false)
internal VfxPlayer.Effect SpawnWc3ChestEffect(string effectPath, Unit caster, int victimId, UnitViews.Entry victim, float duration, float scale = 1.6f, bool destroyImmediate = false)
internal void TriggerFirstPersonInspect(Unit unit, bool freshPress)
internal void TriggerFirstPersonKnifeSwing(Unit unit, bool heavy)
internal void TriggerHitFlash(int unitId, float duration = 0.12f)
internal bool TryFindNearestVisibleHeroSilhouetteWorldPos(Vector3 fromWorld, out Vector3 nearestWorld)
internal bool TryGetDoubleOffset(int unitId, out Vector3 offset)
internal bool TryGetDrawnSimPosition(int unitId, out Vector2 simPos)
bool TryGetHudAnchor(int unitId, out Vector3 groundPosition, out Vector3 headPosition)
internal bool TryGetMapPropVisual(int propId, out Bounds worldBounds, out Vector3 topAnchor)
internal bool TryGetPickCapsule(int unitId, Unit unit, out Vector3 bottom, out Vector3 top, out float radius)
```

### VfxLibrary
```csharp
static readonly Func<string, SpriteSheet> SheetFunc
static ParticleSystemDefinition Definition(string path)
static Texture2D Gradient(TextureLayer layer)
internal static Texture2D LayerTexture(TextureLayer layer)
static Texture2D MaterialTexture(string path)
static MdxDefinition Mdx(string path)
static IParticleModel Model(string vmdlPath)
static UnityParticleModel ModelOf(GameObject prefab)
static Dictionary<string, string> ParseVmatKeys(string vmatText)
static SpriteSheet Sheet(string vtexPath)
static ValueTuple<Texture2D, SpriteSheet> Texture(string vtexPath)
static string Vmat(string vmatPath)
static Texture2D Wc3Texture(string normalizedStem)
```

### VfxPlayer
```csharp
const float Wc3UnitScale = 0.65f
static bool HasActiveEffects { get; }
static bool HasPendingGpuWarmup { get; }
static int MaxDynamicLights { get; set; }
static void BindGlobals(RasterCommandBuffer cmd, in VfxPlayer.CameraGlobals g)
static bool CameraWantsSceneColor(Camera camera)
static List<VfxPlayer.DrawCall> Collect(Camera camera, out VfxPlayer.CameraGlobals globals)
static VfxPlayer.BladeRibbon CreateBladeRibbon(Transform bladeBase, Transform bladeTip, string texturePath = "textures/ribbonblur1", float lifeSpan = 0.25f, float emissionRate = 50f, float alpha = 0.6f, float baseLerp = 0.08f, float tipLerp = 1f)
static int EditorActiveParticleCount(VfxPlayer.Effect effect)
static VfxPlayer EditorBeginSession(VfxPlayer studioPlayer, Camera previewCamera)
static void EditorEndSession(VfxPlayer previous)
static void EnqueueMaterialWarmup(Material material)
static VfxPlayer.Effect Play(string path, Vector3 position, Quaternion rotation, bool boneAttachment = false)
static void Precache(IEnumerable<string> paths)
static void Precache(string path)
static void Precache(string path, int count)
static void PrecacheWc3Texture(string textureStem)
static void SetControlPointValue(VfxPlayer.Effect effect, int index, Vector3 sourceValue)
static void StepFrame()
static ControlPoint ToBoneAttachmentControlPoint(Vector3 position, Quaternion rotation)
static Vector3 ToSource(Vector3 u)
static Vector3 ToUnity(Vector3 s)
void EditorClearEffects()
void EditorStep(float dt)
bool EditorTryGetBounds(VfxPlayer.Effect effect, out Vector3 minWorld, out Vector3 maxWorld)
```

### VfxPlayer.Effect
```csharp
bool IsAlive { get; }
float Scale { get; set; }
void BreakRibbons()
void Destroy()
void SetBoneAttachmentControlPoint(int index, Vector3 position, Quaternion rotation)
void SetControlPoint(int index, Vector3 position, Quaternion rotation)
void SetControlPointModel(int index, GameObject modelPrefab, GameObject liveInstance = null)
void SetForceModelSpace(bool value)
void SetHueShift(float hueShift)
void SetSequence(int index)
void SetSuppressParticles(bool value)
void SetTint(Color color)
void SetUniformScale(float value)
void Stop()
```

### ViewClock
```csharp
const float MansionFoggedLowPassCutoff = 480f
const float MansionFoggedSfxScale = 0.28f
static float EnvironmentMuffle { get; }
static float EnvironmentMusicScale { get; }
static float EnvironmentSfxScale { get; }
static float MentalDistortion01 { get; }
static void ApplyBulletTimeAudio(AudioSource primary, AudioSource secondary, AudioLowPassFilter lowPass, float unitTimeScale, bool allowEnvironmentMuffle = true)
static float EffectiveAudioPitch(float unitTimeScale)
static float EffectiveEnvironmentLowPassCutoff()
static float EffectiveLowPassCutoff(float unitTimeScale, out bool active, bool allowEnvironmentMuffle = true)
static float EffectiveMusicPitch()
static bool EvaluateMansionSourceMuffle(Vector3 worldPos, out float sfxScale, out float lpCutoff)
static void ResetEnvironmentMuffle()
static void ResetMapShaderClock()
static float ScaledCrossFade(float baseFade, float unitTimeScale)
static void SetMentalDistortion(float target01, float dt = -1f)
static void SetMentalMuffle(float target01, float dt = -1f)
static void StepEnvironmentMuffle(bool muffled, float dt)
static void StepMapShaderClock(float deltaTime, float globalTimeScale, bool paused)
static void StepMentalDistortionClock(float dt)
```

### ViewRuntimeUtils
```csharp
static Mesh BuildFlatRingMesh(string name, int segments, float innerRadius, float outerRadius)
static Mesh BuildUnitQuadMesh(string name, bool xzGround)
static void DestroySafe(Object obj)
static void DestroySafe<T>(ref T obj)
static void DisposeSharedAssets()
static float EaseOutQuad(float t)
static float Frac(float x)
static Mesh GetUnitQuadXY()
static Mesh GetUnitQuadXZ()
static Shader ResolveShader(string refMaterialResourcePath, string shaderName, string fallbackShaderName = "Universal Render Pipeline/Unlit")
static float SmoothRange01(float edge0, float edge1, float x)
static float SmoothStep01(float x)
```

### WorldScale
```csharp
const float MetersPerUnit = 0.01f
static float GroundY(float worldX, float worldZ)
static Quaternion ToRotation(Vector2 dir, Quaternion fallback)
static Vector2 ToSim(Vector3 p)
static Vector3 ToWorld(Vector2 p)
static Vector3 ToWorld(Vector2 p, float simHeight)
static Vector3 ToWorldFlat(Vector2 p)
```

## Fbt.Vfx

### Functions
```csharp
static Function Create(string className, Kv kv, int behaviorVersion)
static bool IsSupported(string className)
```

### MdxDefinition
```csharp
static MdxDefinition Parse(string path, byte[] data)
int GeosetCount { get; }
int ParticleEmitter2Count { get; }
int RibbonEmitterCount { get; }
uint[] BuildGeosetIndices(int geosetIndex)
void CollectMaterialKeys(List<ValueTuple<MdxFilterMode, MdxShadingFlags>> into)
```

### MdxInstance
```csharp
string ActiveSequenceName { get; }
Vector3 BoundsMax { get; }
Vector3 BoundsMin { get; }
bool HasBounds { get; }
int LiveParticleCount { get; }
float Scale { get; set; }
float UnitScale { get; set; }
void BreakRibbons()
void EndCap()
void Fill(in RenderView camera, float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount, List<Wc3DrawCommand> draws, bool indexedQuads = false, bool indexedGeosets = false, bool skipUnshadedNormals = false)
void Reset(int seed)
void SetCamera(in RenderView camera)
void SetPosition(Vector3 sourcePosition)
void SetPositionDeferred(Vector3 sourcePosition)
void SetSequence(int sequenceIndex)
void SetTransform(in ControlPoint cp)
void SetTransformDeferred(in ControlPoint cp)
void Step(float dt)
```

### MdxPath
```csharp
static bool IsMdx(string path)
static string Normalize(string path)
static string StripExtension(string path)
```

### PMath
```csharp
const float FloatEpsilon = 0f
const float Tau = 6.283f
static Vector3 Apply(SetMethodKind method, Vector3 value, Vector3 initial, Vector3 current, float dt)
static float Apply(SetMethodKind method, float value, float initial, float current, float dt)
static Vector3 ApplyVec(string method, Vector3 value, Vector3 initial, Vector3 current, float dt)
static float Bias(float x, float bias)
static float ClampToUnit(float v)
static float Deg(float degrees)
static Matrix4x4 EulerMatrix(Vector3 pitchYawRollDegrees)
static Quaternion EulerQuaternion(Vector3 pyrDegrees)
static float[] FloatScratch(int needed)
static Vector3 GroundNormal(Func<float, float, float> lookup, float x, float y)
static void GrowArrayPreserve<T>(ref T[] arr, int needed)
static Vector3 Hermite(Vector3 a, Vector3 outTan, Vector3 inTan, Vector3 b, float t)
static float Hermite(float a, float outTan, float inTan, float b, float t)
static ulong InitialFieldMask(SetMethodKind method, Field field)
static int[] IntScratch(int needed)
static float Lerp(float a, float b, float t)
static float NormalizedAge(float age, float life)
static ValueTuple<Vector3, Vector3> Orientation(Matrix4x4 transform, Vector3 offset, bool useQuat)
static SetMethodKind ParseSetMethod(string method)
static float PowQuarterSteps(float v, float e)
static void PrepareSkinPalette(ParticleMesh mesh, Matrix4x4[] pose, Matrix4x4[] palette)
static float RadicalInverse(int n, int basis)
static bool ReadsInitial(SetMethodKind method)
static bool ReadsInitial(string method)
static float RemapValClamped(float x, float a, float b, float outA, float outB)
static Vector3 RemapVec(Vector3 v, Vector3 min, Vector3 max, Vector3 outA, Vector3 outB)
static Vector3 SafeNormalize(Vector3 v)
static Vector3 SafeNormalize(Vector3 v, Vector3 fallback, float minLengthSquared = 0f)
static float Saturate(float x)
static float SetMethod(string method, float value, float initial, float current, float dt)
static float SinPi(float x)
static bool SkinVertex(ParticleMesh mesh, int vertex, Matrix4x4[] pose, Matrix4x4 transform, out Vector3 point, bool rigid = false)
static bool SkinVertexPalette(ParticleMesh mesh, int vertex, Matrix4x4[] pose, Matrix4x4[] palette, int paletteCount, Matrix4x4 transform, out Vector3 point, bool rigid = false)
static float Smoothstep(float e0, float e1, float x)
static Vector3 ToEulerDegrees(Quaternion q)
static Vector3 ToEulerRadians(Quaternion q)
static bool TraceGround(Func<float, float, float> lookup, Vector3 start, Vector3 end, out float fraction, bool liftSubmerged = false)
static float TraceLosDistance(ParticleSystem s, Vector3 start, Vector3 end, float distance, float maximum, float scale)
static float TruncateToQuarterSteps(float e)
static Vector3[] VecScratch(int needed)
```

### ParticleSystem
```csharp
const int MaxControlPoints = 64
int FreeSlots { get; }
int HighestControlPoint { get; }
bool IsFinished { get; }
ParticleSystem Root { get; }
void AddParticle(float creationTime)
bool BeginParallelChildStep(float frameTime, out float childFrameTime)
IEnumerable<ParticleSystem> ChildrenInGroup(int groupId)
void ClearControlPointModels()
ControlPoint ControlPoint(int index)
float ControlPointChangeTime(int index)
Vector3 ControlPointPositionAt(int index, float time)
Matrix4x4 ControlPointTransformAt(int index, float time)
void EndCap()
void EndParallelChildStep()
bool HasFinishedEmitting(bool emissionEndIsEnough, bool includeChildren)
bool IsControlPointSet(int index)
bool IsUnwritten(Field f)
bool NeedsBonePoseNow()
float NormalizedAge(int i)
float ParticleAge(int i)
int ParticleId(int i)
int ParticleNumber(int index)
ControlPoint PreviousControlPoint(int index)
void Reset(int seed)
void Restart()
void RestartContinuousEmitters()
void SetControlPoint(int index, ControlPoint cp)
void SetControlPointDirection(int index, Vector3 direction)
void SetControlPointModel(int index, IParticleModel model, IParticleModelObject modelObject)
void SetControlPointOrientation(int index, Vector3 forward, Vector3 left, Vector3 up)
void SetControlPointPosition(int index, Vector3 position)
void SetGroundHeight(Func<float, float, float> lookup)
int SpawnIndex(int index)
T State<T>(object owner)
void Step(float frameTime)
void StepAsChild(float frameTime)
float StepFraction(float time)
void SuppressInstantaneousEmitters()
```

### ParticleSystemDefinition
```csharp
static readonly string[] FunctionLists
const int ParticleCeiling = 20000
void ApplyConstants(ParticleBuffer b)
void ResolveModels(Func<string, IParticleModel> load)
void ResolveSheets(Func<string, SpriteSheet> sheetOf)
```

### Wc3Common
```csharp
static void EmitQuad(ref Wc3Vertex[] vertices, ref int dst, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, float u0, float v0, float u1, float v1, Vector4 color, bool indexedQuads)
static void EmitQuadUv(ref Wc3Vertex[] vertices, ref int dst, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Vector2 uvTL, Vector2 uvBL, Vector2 uvTR, Vector2 uvBR, Vector4 color, bool indexedQuads)
static Vector2 TransformUv(Vector2 uv, in Matrix4x4 uvMat)
```

## Fbt.Tools

### FuyukiDistrictUtils
```csharp
const string OrigReliefCachePath = "Temp/FuyukiReliefOrigPos.bin"
static void AddNode(Transform parent, string name, Mesh mesh, Material mat, MapSurfaceKind roleKind, bool isOccluder)
static void AddNorthCanalFenceRun(FuyukiMeshGen plinthGen, FuyukiMeshGen railBarGen, FuyukiMeshGen lanternFrameGen, FuyukiMeshGen lanternGlowGen, Vector3 from, Vector3 to, float[] lampStations, in NorthCanalLampTemplates lamps, List<Vector3> lightPositions, float[] plinthOnlyStations = null)
static void BuildBench(FuyukiMeshGen stoneGen, FuyukiMeshGen woodGen, Vector3 pos, float yawDeg)
static void BuildLanternPost(FuyukiMeshGen frameGen, FuyukiMeshGen glowGen, Vector3 pos, bool compact = false)
static void EditPrefab(string prefabPath, Func<GameObject, bool> edit)
static void EditPrefab(string prefabPath, Action<GameObject> edit, bool save = true)
static Material EnsureAlphaCutoutMaterial(string path, string texPath, Color tint, float cutoff)
static Material EnsureEmissiveMaterial(string path, Color baseColor, Color emission, float smoothness = 0.2f)
static Material EnsureMaterial(string path, Color baseColor, float metallic, float smoothness)
static Material EnsureTexturedMaterial(string path, Texture baseTex, Color baseColor, float metallic, float smoothness)
static Material EnsureUrpLitMat(string fileName, Shader shader, Color baseColor, Texture2D baseMap, Texture2D bumpMap, float bumpScale, Vector2 tiling, float smoothness, float metallic, Color? emission = null, Texture2D emissionMap = null)
static Transform FindChildByName(Transform root, string targetName)
static Mesh FindOriginalMesh(Dictionary<string, Mesh> lib, Mesh cur, string origAssetPath, string propName = null, params string[] stripSuffixes)
static string GetRelativePath(Transform root, Transform t)
static bool HasTrianglesInRects(Mesh src, Transform xf, Rect[] boxes)
static float Hash01(int n)
static Dictionary<string, Mesh> LoadAssetMeshLookup(string assetPath)
static BotanicalTemplates LoadBotanicalTemplates(string arenaMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/ArenaBase_meshes.asset")
static NorthCanalLampTemplates LoadNorthCanalLampTemplates(string riverMeshesPath = "Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset")
static Dictionary<string, Vector3[]> LoadOrCaptureBaselineVertices(List<ValueTuple<string, Mesh>> meshes)
static Dictionary<string, Mesh> LoadOriginalReliefMeshByGoName(string reliefPrefabPath, string reliefMeshesPath)
static bool PatchChunkGridHoles(Mesh mesh, Rect patchXZ, float fallbackY, bool averageNeighborY = true)
static bool PatchReliefChunks(string reliefPrefabPath, IReadOnlyList<ValueTuple<string, Rect, float>> patchSpecs, bool averageNeighborY = true, Action<GameObject> postPass = null)
static bool PatchReliefChunks(string reliefPrefabPath, IReadOnlyList<ValueTuple<string, Rect>> patchSpecs, float fallbackY, bool averageNeighborY = true, Action<GameObject> postPass = null)
static void SaveMeshLibrary(string assetPath, params Mesh[] meshes)
static void SaveTexturePair(string albPath, string nrmPath, int n, Color32[] albedo, float[] height, float normalStrength, out Texture2D albedoTex, out Texture2D normalTex)
static float SeamlessFbm(float u, float v, int octaves, int baseFreq, int seed)
static float SeamlessValueNoise(float u, float v, int period, int seed)
static string StripDistrictMeshAffixes(string meshName, params string[] extraSuffixes)
static Mesh TrimMeshOutsideRects(Mesh src, Transform xf, string newName, Rect[] boxes, string suffixIfBasePrefix = null)
static void UpdateNightLights(string streetLampsPrefabPath, string groupName, string lampPrefix, IReadOnlyList<Vector3> positions, float heightOffset, Color color, float range, float maxIntensity)
static void UpsertGlowEntry(SerializedProperty arr, Material mat, Color nightEmission)
static void UpsertGlowEntry(SerializedProperty arr, Material mat, Color dayEmission, Color nightEmission)
```

### FuyukiMeshGen
```csharp
static void AddBalustradeRun(FuyukiMeshGen wallGen, FuyukiMeshGen copingGen, FuyukiMeshGen ironGen, Vector3 from, Vector3 to, int segs, in BalustradeSpec spec)
void AddBox(Vector3 center, Vector3 size, float yawDeg = 0f, float tiltDegX = 0f, float tiltDegZ = 0f)
void AddCopingSegment(Vector2 a, Vector2 b, float yBot, float height, float width, float endExtend = 0.04f)
void AddHorizontalCylinderX(Vector3 center, float radius, float lengthX, int sides = 12)
void AddMiteredCopingRun(Vector2[] pts, float yBot, float height, float width, float endExtend = 0.02f)
void AddMiteredWallRun(Vector2[] pts, float yBot, float yTop, float thickness)
void AddPier(Vector2 xz, float yBot, float yTop, float width, FuyukiMeshGen copingGen, float capH = 0.08f)
void AddPitchedRoof(Vector3 baseCenter, float widthX, float depthZ, float eaveH, float ridgeH, float yawDeg = 0f)
void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
void AddRawTri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 uva, Vector2 uvb, Vector2 uvc)
void AddRod(Vector3 a, Vector3 b, float radius, int sides = 8, bool capEnds = false)
void AddSlopedSpandrel(Vector2 botXZ, Vector2 topXZ, float yBot, float yTop0, float yTop1, float width, FuyukiMeshGen copingGen, float copeH = 0.055f, float copeOverhang = 0.01f)
void AddSlopedWingBlock(Vector2 botXZ, Vector2 topXZ, float yBot, float yTop0, float yTop1, float width, FuyukiMeshGen copingGen)
void AddStairHandrail(Vector3 bot, Vector3 top, float railH = 0.78f, float railWidth = 0.05f, float postWidth = 0.045f, float endPad = 0.08f, int postDivisions = 3)
void AddTaperedCylinder(Vector3 baseCenter, float rBot, float rTop, float height, int sides = 12)
void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
void AddVerticalCylinder(Vector3 baseCenter, float radius, float height, int sides = 12)
void AddWallSegment(Vector2 a, Vector2 b, float yBot, float yTop, float thickness)
Mesh ToMesh(string name)
```
