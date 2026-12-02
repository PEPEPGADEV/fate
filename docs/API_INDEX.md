# Public API Index

Auto-generated via `Fbt/Docs/Regenerate API Index` (`ApiIndexGenerator.Regenerate`).
Verified against code by `DocsFreshnessTests.ApiIndex_IsUpToDate`.

## Fbt.Core

### Ability
```csharp
bool AimOnHudClick { get; }
float AreaHint { get; }
int BaseCombatLevel { get; }
bool CanUseWhileStunned { get; }
bool CastCountsUp { get; }
bool CenterRangeOnOwnerHero { get; }
ValueTuple<float, float> ChargeCooldown { get; }
DamageKind DamageKind { get; }
bool IsCombo { get; }
bool IsPassive { get; }
bool IsReady { get; }
float RangeHint { get; }
bool RequiresUnitTarget { get; }
float UnitCastRange { get; }
float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
bool AimOnHudClickFor(Unit caster)
bool AllowsOptionalUnitTarget(Unit caster)
Ability AltSlotAbility(Simulation sim, Unit caster)
bool CanBypassCooldown(Unit caster)
bool CanUseInCurrentState(Simulation sim, Unit caster)
float CastDisplayValue(Unit caster)
float CastFraction(Unit caster)
float CastTimeFor(Unit caster)
int EffectiveCombatLevel(Unit caster)
float EffectiveCooldown(Unit caster)
bool HasTargetMark(Unit owner, int targetId, out float remainingSeconds)
bool HidesHud(Unit caster)
bool HidesOtherSlots(Unit caster, int slotAbilityIndex)
bool IsExhausted(Simulation sim, Unit caster)
bool IsLocked(Simulation sim, Unit caster)
bool IsToggleOn(Unit caster)
bool IsValidTarget(Simulation sim, Unit caster, CastTarget target)
long MinRecastTicks(float timeScale, bool wtf = false)
int QueuedOrderCount(Unit caster, int abilityIndex)
float RangeHintFor(Unit caster)
ValueTuple<int, int> SlotCounter(Unit caster)
bool TryGetResourceBar(Unit caster, out ResourceBarState state)
```

### BlackMarketState
```csharp
const float AuctionDuration = 30f
const int BidStep = 250
const int MaxLots = 8
static IReadOnlyList<BlackMarketTierInfo> TierDefinitions { get; }
static bool IsLotItem(ItemId item)
IReadOnlyList<BlackMarketLot> Lots { get; }
```

### ClientOrderQueue
```csharp
const int MaxDiscrete = 4
int PendingDiscreteCount { get; }
void Clear()
Order DequeueTick()
void Enqueue(Order order, bool continuous = false)
```

### HeroData
```csharp
static Dictionary<string, object> Ability(string name)
static bool HasAbility(string name)
static bool HasHero(string name)
static Dictionary<string, object> Hero(string name)
static void Load(string kvText)
static float Value(string ability, string key)
```

### ItemCatalog
```csharp
static readonly ItemId[] BaseShopItems
const string BatKey = "item_bat"
static readonly ItemId[] BlackMarketExclusives
const string BlackMarketGuardKey = "item_black_market_guard"
const string DanteClockKey = "item_dante_clock"
const string FatePigKey = "item_fate_pig"
const string GuardCharmKey = "item_guard_charm"
const string HolyGrailAntiStunKey = "item_holy_grail_anti_stun"
const string IkkiRelicKey = "item_ikki_relic"
const string KawarimiKey = "item_kawarimi"
const int MainSlotCount = 6
const ItemId MaxItemId = ItemId.VespaRelic
const string PigBrickKey = "item_pig_brick"
const string PigBrickPointKey = "item_pig_brick_point"
const string RelicTokenKey = "item_hero_relic"
const int StashSlotCount = 6
const string StrashilkaKey = "item_strashilka"
const string TohsakaTokiomiKey = "item_tohsaka_tokiomi"
const int TotalSlotCount = 12
const string VanishStepKey = "item_vanish_step"
const string VespaRelicKey = "item_vespa_relic"
const string WardObserverKey = "item_fate_ward_observer"
const string WardSentryKey = "item_fate_ward_sentry"
const string ZelretchSwordKey = "item_zelretch_sword"
const string ZenitsuRelicKey = "item_zenitsu_relic"
static byte AntiStunCharges { get; }
static float AntiStunCooldown { get; }
static float AntiStunDuration { get; }
static float BatBehindDistance { get; }
static float DanteClockCooldown { get; }
static float DanteClockDuration { get; }
static float FatePigChargeTime { get; }
static float FatePigCooldown { get; }
static float FatePigMaxDamage { get; }
static float FatePigMaxRadius { get; }
static float FatePigMaxStun { get; }
static float FatePigSpeed { get; }
static float GuardCharmCooldown { get; }
static float GuardCharmDuration { get; }
static int GuardCharmLevel { get; }
static float IkkiRelicBonusAgility { get; }
static float IkkiRelicDuration { get; }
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
static float ReactionCharmCooldown { get; }
static float ReactionCharmDuration { get; }
static float ReactionCharmThreshold { get; }
static int RelicCost { get; }
static float StrashilkaHitDamage { get; }
static float StrashilkaHitStun { get; }
static float StrashilkaRadius { get; }
static float StrashilkaStunDuration { get; }
static float StrashilkaThrowDamage { get; }
static float StrashilkaThrowDistance { get; }
static float TohsakaRadius { get; }
static float TohsakaStunDuration { get; }
static float VanishStepBlinkRange { get; }
static float VanishStepCooldown { get; }
static float VanishStepHideDelay { get; }
static float VanishStepHideDuration { get; }
static float VespaRelicBleedAgiMultiplier { get; }
static float VespaRelicBleedDuration { get; }
static int VespaRelicBleedMaxStacks { get; }
static int VespaRelicBleedStackDecay { get; }
static float VespaRelicBleedTremorBurstRatio { get; }
static int VespaRelicFBlinkCharges { get; }
static float VespaRelicFBlinkRange { get; }
static float WardObserverLifetime { get; }
static float WardSentryLifetime { get; }
static float WardSentryTrueSightRange { get; }
static float ZelretchCooldown { get; }
static float ZelretchEmptyCooldown { get; }
static float ZenitsuRelicMarkChargeGain { get; }
static float AreaHint(ItemId id)
static float BaseCooldown(ItemId id)
static float CastRange(ItemId id)
static int CombatLevelOf(ItemId id)
static int Cost(ItemId id)
static byte InitialCharges(ItemId id)
static bool IsActive(ItemId id)
static bool IsBaseShopItem(ItemId id)
static bool IsDroppable(ItemId id)
static bool IsImmediate(ItemId id, bool hasUpgradedIlya = false)
static bool IsRelic(ItemId id)
static bool IsSellable(ItemId id)
static bool IsStackable(ItemId id)
static byte MaxStackCharges(ItemId id)
static ItemId RelicForHero(string loadout)
static string SharedCooldownGroup(ItemId id)
static ItemTargetKind TargetKindOf(ItemId id)
```

### Loadouts
```csharp
const string HeraclesSummon = "heracles_summon"
const string HeroDecoy = "hero_decoy"
const string Ikki = "ikki"
const string IkkiHero = "npc_dota_hero_juggernaut_template"
const string Ilyasviel = "ilyasviel"
const string Kiritsugu = "kiritsugu"
const string Len = "len"
const string LiShuwen = "li_shuwen"
const string LiShuwenHero = "npc_dota_hero_li_shuwen_template"
static readonly IReadOnlyList<string> PlayableHeroes
static readonly IReadOnlyList<string> PlayableMasters
const string Proto = "proto"
const string Rin = "rin"
const string StrashilkaHunter = "strashilka_hunter"
const string StrashilkaMine = "strashilka_mine"
const string Vespa = "vespa"
const string VespaHero = "npc_dota_hero_vespa_template"
const string WardObserver = "ward_observer"
const string WardSentry = "ward_sentry"
const string Zenitsu = "zenitsu"
const string ZenitsuHero = "npc_dota_hero_zuus_template"
static string HeroKey(string loadout)
static bool IsKnownLoadout(string loadout)
static bool IsMaster(string loadout)
static IReadOnlyList<int> Slots(string loadout)
```

### MapNavGrid
```csharp
const float CliffSightHeight = 118f
const int HeaderSize = 40
const int MaxMoveWaypoints = 64
const float MaxStepHeight = 48f
const byte NavDashPassable = 8
const byte NavSightBlocked = 4
const byte NavTree = 2
const byte NavWalkable = 1
const int SmallObstacleMaxCells = 8
const int SmallObstacleMaxSpan = 4
const byte ZoneAotk = 2
const byte ZoneArena = 1
const byte ZoneOutside = 0
const byte ZoneUbw = 3
static MapNavGrid Create(int width, int height, float cell, float originX, float originY, int heightWidth, int heightHeight, float heightCell, byte[] flags, byte[] zones, float[] heights)
ReadOnlySpan<byte> Flags { get; }
ReadOnlySpan<float> Heights { get; }
float WallMargin { get; }
ReadOnlySpan<byte> Zones { get; }
bool CanStepCells(int fromCol, int fromRow, int toCol, int toRow)
Vector2 CellCenter(int col, int row)
float CellCenterHeight(int col, int row)
int CellIndex(float x, float y)
void CellOf(float x, float y, out int col, out int row)
Vector2 ClampBlink(Vector2 from, Vector2 desired)
Vector2 ClampPointInCell(int col, int row, Vector2 pos)
ushort ComponentId(float x, float y)
float GroundHeight(float x, float y)
bool HasLineOfSight(Vector2 from, Vector2 to)
bool HasSightBlocker(float x, float y)
bool HasTree(float x, float y)
bool IsBlocked(float x, float y)
bool IsCellDashTraversable(int col, int row)
bool IsCellTraversable(int col, int row)
bool IsDashTraversable(float x, float y)
bool IsDashTraversablePoint(float x, float y)
bool IsExterior(float x, float y, byte zone)
bool IsTraversable(float x, float y)
bool IsTraversableInZone(float x, float y, byte requiredZone)
bool IsWalkablePoint(float x, float y)
bool LineFree(Vector2 from, Vector2 to)
Vector2 NearestFree(Vector2 pos, byte requiredZone = 0, ushort requiredComponent = 0)
Vector2 NearestFreeInComponent(Vector2 pos, ushort requiredComponent, byte fallbackZone = 0)
Vector2 ResolveMoveGoal(Vector2 start, Vector2 desired, ushort requiredComponent, byte zone, out bool isExterior)
Vector2 SettleDashPosition(Vector2 pos, Vector2 fallbackFrom, byte requiredZone = 0, ushort requiredComponent = 0)
void StampCircleMask(Vector2 center, float radius, byte[] mask, float featherUnits = 96f)
void StampSightMask(Vector2 viewerPos, float radius, byte[] mask, float featherUnits = 96f)
bool TraceDashSegment(Vector2 from, Vector2 to, out Vector2 lastFree)
bool TraceSegment(Vector2 from, Vector2 to, out Vector2 lastFree)
bool TryGetZoneWalkBounds(byte zoneId, out Vector2 min, out Vector2 max)
bool TryLoadBytes(ReadOnlySpan<byte> data, out string error)
void WriteBytes(BinaryWriter writer)
byte ZoneId(float x, float y)
```

### Modifier
```csharp
float AgilityBonus { get; }
float BarrierAmount { get; }
float BarrierMaxAmount { get; }
bool BlocksActions { get; }
int CombatLevelBonus { get; }
int DefenseLevelBonus { get; }
bool DisablesHealing { get; }
bool DisablesPassives { get; }
bool Disarms { get; }
float IncomingDamageAmpPercent { get; }
float IncomingDamageReductionPercent { get; }
bool InfiniteDuration { get; }
float IntelligenceBonus { get; }
float MoveSpeedAbsolute { get; }
float MoveSpeedBonus { get; }
float MoveSpeedPercent { get; }
float OutgoingDamagePercent { get; }
float ResourceGainPercent { get; }
bool Silences { get; }
float StrengthBonus { get; }
bool Stuns { get; }
bool SurvivesDeath { get; }
float TurnRatePercent { get; }
float VerticalOffset { get; }
bool CanDispel(bool strong, bool buffs, bool debuffs)
```

### NavPathfinder
```csharp
bool FindPath(MapNavGrid grid, Vector2 startPos, Vector2 goalPos, List<Vector2> outFollowingWaypoints, out Vector2 firstTarget)
```

### Order
```csharp
static Order None { get; }
static Order AttackMove(Vector2 point)
static Order AttackUnit(int unitId, Vector2 point)
static Order Cast(int abilityIndex, Vector2 point)
static Order CastLine(int abilityIndex, Vector2 point, float angle)
static Order CastOn(int abilityIndex, int unitId, Vector2 point)
static Order Move(Vector2 point)
static Order Stop()
static Order UseItem(int slot, Vector2 point = default, int targetUnitId = -1)
Order WithMaster(bool forMaster = true)
Order WithNoCancel(bool noCancel = true)
```

### RoundState
```csharp
const float BaseShopRadius = 900f
const int BoonAntiStun = 2
const int BoonEmpoweredSeals = 3
const int BoonMasterUpgrade = 4
const int BoonStats = 1
const float DefaultBuyTime = 5f
const float DefaultZoneRadius = 1200f
const float DefeatConfirmDuration = 7f
const int GrailBoonCount = 4
const int GrailGrantRound = 6
const float GrailStatBonus = 25f
const float RoundDuration = 120f
const int RoundGold = 2500
const int RoundWinTarget = 12
const float SellGraceDuration = 10f
const float ZoneCaptureTime = 15f
bool InBuyPhase { get; }
bool MatchEnded { get; }
int ScoreOf(int team)
Vector2 SpawnOf(int team)
bool TryGetActiveDefeatCountdown(out int team, out float remaining)
float ZoneProgressOf(int team)
```

### Simulation
```csharp
const int EventRetentionTicks = 30
const float HeroAttackAcquireRange = 400f
const float HeroAttackInterval = 1.5f
const float HeroAttackPoint = 0.35f
const float HeroVisionRange = 1800f
const float HullRadius = 24f
const float ItemCastTurnToleranceCos = 0.98f
const float MasterVisionRange = 1200f
const int MaxEvents = 64
const int MaxRewindTicks = 12
const float ObserverWardVisionRange = 1600f
const float TickDt = 0.017f
const int TickRate = 60
const float WardAttackInterval = 0.6f
const float WardAttackRange = 200f
static int BoostCombatLevel(Unit caster, int level)
static int BoostDefenseLevel(Unit caster, int level)
static bool CanUnitAct(Unit unit)
static Vector2 DeflectNormal(Vector2 direction, Vector2 offset, bool leftWhenCentred)
static void Face(Unit unit, Vector2 direction, bool instant)
static bool IsRoundHero(Unit u)
static Vector2 SafeDirection(Vector2 from, Vector2 to, Vector2 fallback, out double distance)
static Vector2 SafeForward(Unit unit)
IReadOnlyList<SimEvent> Events { get; }
IReadOnlyList<Projectile> Projectiles { get; }
IReadOnlyList<Unit> Units { get; }
bool Wtf { get; set; }
Ability ActiveForm(Unit unit, int index)
void AddHolyGrailShards(Unit hero, int amount)
bool AddRoundWin(int team)
bool AddTalentCurrency(Unit hero, TalentTier tier, int amount)
bool Apply(Unit unit, InputFrame frame)
bool Apply(Unit unit, Order order)
float ApplyDamage(Unit source, Unit target, float amount, bool bypassInvulnerability = false, float preResistanceAmount = -1f, bool isDirect = true)
DefenseModifier ApplyDefense(Unit target, Unit caster, int level, float duration, float angle, ParryKind parry, Ability source = null, bool persistent = false)
void ApplyKnockback(Unit target, Unit caster, Vector2 direction, float distance, float duration, float height = 0f, bool isDirect = true, Ability source = null)
float ApplyMagicalDamage(Unit source, Unit target, float rawAmount, bool bypassInvulnerability = false, bool isDirect = true)
T ApplyModifier<T>(Unit target, Unit caster, float duration, bool isDirect = true)
bool BuyHeroRelic(Unit hero)
bool BuyShopItem(Unit hero, ItemId id)
bool CanAffect(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false)
bool CanHitEnemy(Unit caster, Unit target, bool isDirect = false, bool bypassInvulnerability = false)
void CancelCast(Unit unit, bool startCooldown)
void CompleteCast(Unit unit)
void DestroyProjectile(Projectile p, bool silent = true, ProjectileEnd reason = ProjectileEnd.Manual)
bool DiscardItem(Unit hero, int slot)
void Dispel(Unit target, bool strong, bool buffs = false, bool debuffs = true)
void EndRound(int winner, RoundEndReason reason = RoundEndReason.Forced)
Vector2 FindClearSpace(Unit unit, Vector2 desired)
void ForceEndHeroCombos(Unit hero)
void GetArenaBounds(Vector2 referencePos, out Vector2 min, out Vector2 max)
Unit GetHero(Unit unit)
Unit GetMaster(Unit unit)
int GetSellRefund(Unit hero, int slot)
Unit GetUnit(int id)
bool GiveBlackMarketLot(Unit hero, ItemId item)
bool GiveHeroRelic(Unit hero)
bool HasLenOrderCancel(Unit unit)
bool HasTeamEnemyFogVision(int viewerTeam)
bool HasTeamSight(Vector2 point, int viewerTeam)
bool HasTeamTargetReveal(Unit target, int viewerTeam)
bool HasTrueSight(Unit target, int viewerTeam)
bool HasUnitCollision(Unit unit)
float Heal(Unit target, float amount)
bool HidesHud(Unit unit)
bool IsInBaseShop(Unit hero)
bool IsSlotVisible(Unit unit, int abilityIndex)
bool IsVisibleToTeam(Unit target, int viewerTeam)
bool IssueAttackMove(Unit unit, Vector2 point, bool allowCancel = true)
bool IssueCast(Unit unit, Ability ability, CastTarget target)
bool IssueMove(Unit unit, Vector2 point, bool allowCancel = true)
bool IssueStop(Unit unit)
Projectile LaunchProjectile(Unit source, Ability ability, Vector2 direction, float speed, float distance, float duration, bool slowImmune = false)
Projectile LaunchProjectile(Unit source, Ability ability, Vector2 direction, float speed, float distance, float duration, ProjectileParams p, bool slowImmune = false, Vector2? origin = null, ItemId sourceItem = ItemId.None)
Projectile LaunchTrackingProjectile(Unit source, Ability ability, Unit target, float speed, float duration, ProjectileParams p, float distance = 1000000000f, bool slowImmune = false, Vector2? origin = null, ItemId sourceItem = ItemId.None)
void OnRoundStart()
bool PlaceBlackMarketBid(Unit hero, int lotIndex, int amount)
Projectile ProjectileOf(Unit source, Ability ability)
int QueuedCountForSlot(Unit unit, int abilityIndex)
void ReadState(BinaryReader r)
void Rematch()
void RemoveDefense(Unit target, Ability source)
void ResetFirstRoundForMatchStart()
void ResetOncePerRound(Unit hero)
bool ResetTalents(Unit hero, bool refundCurrency = true)
void ResolveBlackMarketAuction()
DefenseResult ResolveDefense(Unit target, int attackLevel, Vector2 travel, Vector2 attackPosition, bool canParry, out Vector2 normal, Vector2? targetPosition = null, bool isProjectile = false, float blockedDamage = 0f)
void RestartRound()
void RestoreTrainingUnits()
Vector2 SeenPosition(Unit attacker, Unit target)
bool SellItem(Unit hero, int slot)
void SetHeroLoadout(Unit hero, string heroLoadout, bool refill = true)
void SetMasterLoadout(Unit master, string masterLoadout, bool refill = true)
Unit Spawn(int team, Vector2 position, float maxHealth, float moveSpeed, string loadout = null)
Unit SpawnMaster(Unit hero, string masterLoadout)
bool SpendHolyGrailShard(Unit hero, int boon)
void StartBlackMarketAuction()
void StartDash(Unit unit, Ability source, Vector2 destination, float speed, DashParams p, bool slowImmune = false)
void StartMatch(Vector2 team0Spawn, Vector2 team1Spawn, Vector2? captureZoneCenter = null, bool startRoundImmediately = true, float buyTime = 0f)
void StartRound()
void Step()
bool SwapItemSlots(Unit hero, int fromSlot, int toSlot)
void SyncZelretchSword(Unit master)
bool TransferStashToInventory(Unit hero)
bool TryAddItem(Unit hero, ItemId id, bool preferMain = true)
bool TryGetResourceBar(Unit unit, out ResourceBarState state)
void TweenProjectileDirection(Projectile p, float degrees, float duration)
float UnitHeight(Unit unit)
bool UnlockTalent(Unit hero, int nodeIndex)
bool UseItem(Unit unit, int slot, Vector2 point = default, int targetUnitId = -1)
void WriteState(BinaryWriter w, bool includeHistory = true)
```

### TalentCatalog
```csharp
static readonly TalentNodeDef[] DefaultTree
const byte LeftYellowGroup = 1
const int MaxCurrency = 999
const byte NoExclusiveGroup = 0
const int RedCount = 2
const byte RedGroup = 3
const byte RightYellowGroup = 2
const int TotalCount = 14
const ushort ValidMask = 16383
static readonly TalentNodeDef[] VespaTree
const int WhiteCount = 8
const int YellowCount = 4
static bool ArePrerequisitesMet(string loadout, ushort unlockedMask, int nodeIndex)
static bool CanUnlock(Unit hero, int nodeIndex)
static int CountUnlocked(ushort unlockedMask, TalentTier tier, string loadout = null)
static int CountUnlockedTotal(ushort unlockedMask, string loadout = null)
static bool HasAnyUnlockable(Unit hero)
static bool IsExcluded(string loadout, ushort unlockedMask, int nodeIndex)
static IReadOnlyList<TalentNodeDef> TreeForHero(string loadout)
static bool TryGetExcludedBy(string loadout, ushort unlockedMask, int nodeIndex, out int chosenIndex)
static bool TryGetNode(string loadout, int index, out TalentNodeDef node)
```

### TrainingDummyState
```csharp
const float AutoHealDelay = 2f
const float ComboResetDelay = 2f
float ComboDps { get; }
bool IsDummyHero(Simulation sim, Unit unit)
bool IsInfiniteHpTarget(Simulation sim, Unit unit)
void ResetCombo()
```

### Unit
```csharp
const int MaxBufferedOrders = 2
const int TimeChannelCount = 5
IReadOnlyList<Ability> Abilities { get; }
float Agility { get; }
bool AreMasterAbilitiesRevoked { get; }
bool ArePassivesDisabled { get; }
bool AreSealsRevoked { get; }
float Barrier { get; }
float BaseTimeScale { get; set; }
int BufferedOrderCount { get; }
IReadOnlyList<Order> BufferedOrders { get; }
int CombatLevelBonus { get; }
float CurrentMoveSpeed { get; }
float CurrentTurnRate { get; }
int DefenseLevelBonus { get; }
bool GrantsEnemyFogVision { get; }
bool HasBlackMarketGuard { get; }
bool HasFreePathing { get; }
bool HasPendingCast { get; }
bool HasPendingItem { get; }
bool HasUnitCollision { get; }
bool HealingDisabled { get; }
float IncomingDamageMultiplier { get; }
float IncomingDamageReduction { get; }
float Intelligence { get; }
ReadOnlySpan<ItemSlot> Inventory { get; }
bool IsAlive { get; }
bool IsAnchored { get; }
bool IsAntiStunned { get; }
bool IsComboAnchored { get; }
bool IsComboProtected { get; }
bool IsDirectOnly { get; }
bool IsDisarmed { get; }
bool IsHiddenByItem { get; }
bool IsInvisible { get; }
bool IsProtected { get; }
bool IsSilenced { get; }
bool IsStunned { get; }
bool IsTargetable { get; }
float MaxBarrier { get; }
float MaxStunRemaining { get; }
IReadOnlyList<Modifier> Modifiers { get; }
Vector2? MoveTarget { get; }
IReadOnlyList<Vector2> MoveWaypoints { get; }
float OutgoingDamageMultiplier { get; }
float ResourceGainMultiplier { get; }
bool RevealsOwnerToEnemies { get; }
float Strength { get; }
float TimeScale { get; set; }
int TotalTalentCurrency { get; }
T AddAbility<T>(T ability)
void ClearAllChannelMultipliers()
void ClearChannelMultiplier(TimeChannel channel)
int FindItemSlot(ItemId id)
int FindOpenSlot(bool includeStash)
int FindOpenStashSlot()
float GetChannelMultiplier(TimeChannel channel)
int GetTalentCurrency(TalentTier tier)
bool HasAbility(Ability ability)
bool HasGrailBoon(int boon)
bool HasItem(ItemId id)
bool HasTalent(int index)
void SetChannelMultiplier(TimeChannel channel, float multiplier)
float TimeScaleFor(TimeChannel channel)
```

## Fbt.Net

### GameNet
```csharp
const float DraftHeroDuration = 30f
const float DraftMasterDuration = 45f
const string PlayerNamePrefKey = "Fbt.Lobby.PlayerName"
static void ClearActiveNav(MapNavGrid nav)
static void SetActiveNav(MapNavGrid nav)
bool CanPreview { get; }
bool HasPendingSessionStart { get; }
IReadOnlyList<LobbySlotInfo> LobbySlots { get; }
NetworkManager Network { get; }
float PreviewSpeed { get; set; }
TrainingDummyState TestDummy { get; }
bool TestNoTimeLimit { get; set; }
bool Wtf { get; set; }
void Disconnect()
bool IsUnitDisconnected(int unitId)
bool Join(string address = "localhost")
void QueueOrder(Order order, bool continuous = false, int commandUnitId = -1)
void RequestBlackMarketBid(int lotIndex, int amount)
void RequestBuyRelic()
void RequestBuyShopItem(ItemId item)
void RequestDiscardItem(int slot)
void RequestPickHero(string heroLoadout, bool lockIn)
void RequestPickMaster(string masterLoadout, bool lockIn)
void RequestRematch()
void RequestReturnToDraft()
void RequestSellItem(int slot)
void RequestSetReady(bool ready)
void RequestSetTeam(byte team)
void RequestSpendGrailBoon(int boon)
void RequestStartDraft()
void RequestStartImmediate()
void RequestSwapItemSlots(int fromSlot, int toSlot)
void RequestTogglePause()
void RequestTransferStash()
void RequestUnlockTalent(int nodeIndex)
bool RestoreTestHeroes()
bool RunSoloTest(Action<Simulation, Unit> action)
bool RunSoloTest(Func<Simulation, Unit, bool> action)
bool SelectTestHero(int unitId)
bool SetTestDummyEnabled(bool enabled)
bool SpawnTestEnemy(string loadout, string masterLoadout = null)
bool StartLobbyRoom()
bool StartQuickPlay()
```

## Fbt.View

### AbilityVisual
```csharp
const string HeraclesAppearEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_fire_appereance.vpcf"
const string HeraclesChargeEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_ground_charge.vpcf"
const string HeraclesHitEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_hit.vpcf"
const string HeraclesRoarEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_roar.vpcf"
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
const string LenDashEffect = "particles/main/masters/len/len_f/len_dash.vpcf"
const string LenHitImpulseEffect = "particles/main/vfx/vfx_hit_impulse.vpcf"
const string LenSweepEffect = "particles/main/masters/len/len_f/ursa_fury_sweep_right.vpcf"
const string ParryEffect = "particles/main/vfx/parry/parry_ember.vpcf"
const string RinShotEffect = "particles/main/masters/rin/rin_f/rin_projectile.vpcf"
const string RinShotStartEffect = "particles/main/masters/rin/rin_f/rin_projectile_start.vpcf"
const string RinStoneEffect = "particles/main/masters/rin/rin_f/rin_explosion_explode_cracker_intact.vpcf"
const string SealDEffect = "particles/valve/abaddon/abaddon_death_coil_explosion.vpcf"
const string SealEEffect = "particles/main/masters/e_seal_release.vpcf"
const string SealQPreviewEffect = "particles/main/masters/q_seal_fadein.vpcf"
const string SealQWEffect = "particles/main/masters/q_w_seal.vpcf"
const string StunEffect = "particles/main/vfx/vfx_stun.vpcf"
static AbilityVisual BoostOf(Unit unit)
static AbilityVisual For(Ability ability, bool boosted = false)
static AbilityVisual ForSlot(Simulation world, Unit unit, int index, out Ability shown)
Texture2D IconTexture { get; }
string GetDescription(Ability ability, Unit caster)
```

### DuelTopBar
```csharp
void Update(Simulation world, Simulation remote, Unit own)
```

### FogOfWarView
```csharp
static void Clear()
static void Dispose()
static void SampleMinimapRect(Rect mapBounds, int width, int height, byte[] rgbaOut)
static void Update(Simulation world, Unit ownUnit, UnitViews views = null, bool active = true)
```

### FollowCamera
```csharp
static void Shake(float magnitude, float seconds)
void CenterOn(Vector3 worldPos)
```

### GameCursor
```csharp
const int Size = 32
static void Apply(CursorState state)
static Texture2D GetTexture(CursorState state)
static void Reset()
static CursorState ResolveState(bool overWorld, bool lobbyBlocking, bool attackArmed, bool abilityOrItemArmed, bool hasHoveredUnit, bool hoveredIsEnemy)
```

### GameSettings
```csharp
static readonly InputBind DefaultAttackMoveBind
static readonly InputBind DefaultCameraCenterBind
static readonly InputBind DefaultCameraToggleBind
const int DefaultEdgePanWidth = 20
static readonly InputBind[] DefaultItemBinds
static readonly InputBind DefaultMatchMenuBind
static readonly InputBind DefaultPauseMatchBind
static readonly InputBind DefaultScoreboardBind
static readonly InputBind DefaultSelectHeroBind
static readonly InputBind DefaultSelectMasterBind
static readonly InputBind[] DefaultSlotBinds
static readonly Key[] DefaultSlotKeys
static readonly InputBind DefaultStopBind
static readonly InputBind DefaultSwitchControlBind
static readonly int[] FpsLimitChoices
const int ItemSlotCount = 6
const int MaxCameraDistance = 200
const int MaxEdgeWidth = 40
const int MaxFreeCameraSpeed = 6000
const int MaxRenderScale = 100
const int MaxUiScale = 150
const int MinCameraDistance = 15
const int MinEdgeWidth = 2
const int MinFreeCameraSpeed = 1000
const int MinRenderScale = 50
const int MinUiScale = 70
const int SlotCount = 8
static GameSettings Current { get; }
static string FormatKey(Key key)
static string GetActionLabel(ActionBinding action)
static string GetItemSlotLabel(int slot)
static string GetSlotLabel(int slot)
static bool IsBindableKey(Key key)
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
int FpsLimit { get; set; }
int FreeCameraSpeed { get; set; }
bool HoverHighlight { get; set; }
float InterfaceVolume { get; }
int InterfaceVolumePercent { get; set; }
float MasterVolume { get; }
int MasterVolumePercent { get; set; }
bool MusicEnabled { get; set; }
bool MusicRepeat { get; set; }
bool MusicShuffle { get; set; }
float MusicVolume { get; }
int MusicVolumePercent { get; set; }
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
bool ShowBarNumbers { get; set; }
bool ShowCombatText { get; set; }
bool ShowControlsHint { get; set; }
bool ShowHealthBars { get; set; }
bool ShowPerformanceStats { get; set; }
Key[] SlotKeys { get; }
bool Ssao { get; set; }
int TextureQuality { get; set; }
bool UiClicksEnabled { get; set; }
float UiScale { get; }
int UiScalePercent { get; set; }
bool VSync { get; set; }
bool WheelCameraZoom { get; set; }
void ApplyAudio(bool appFocused = true)
void ApplyVideo(Camera cam, bool applyResolution = false)
InputBind GetActionBind(ActionBinding action)
CastMode GetEffectiveAttackMoveCastMode()
CastMode GetEffectiveItemCastMode(int slot)
CastMode GetEffectiveSlotCastMode(int slot)
InputBind GetItemBind(int slot)
CastMode GetRawItemCastMode(int slot)
CastMode GetRawSlotCastMode(int slot)
InputBind GetSlotBind(int slot)
Key GetSlotKey(int slot)
void Load()
bool RebindAction(ActionBinding action, Key key)
bool RebindSlot(int slot, Key key)
void ResetTab(string tabId)
void ResetToDefaults()
void Save()
string SetActionBind(ActionBinding action, InputBind bind)
void SetCastMode(int slot, CastMode mode)
string SetItemBind(int slot, InputBind bind)
void SetItemCastMode(int slot, CastMode mode)
string SetSlotBind(int slot, InputBind bind)
```

### HeroVisual
```csharp
static HeroVisual For(string loadout)
Texture2D PortraitTexture { get; }
Texture2D TopBannerTexture { get; }
```

### HudMinimap
```csharp
VisualElement Root { get; }
void Dispose()
void Update(Simulation world, Simulation remote, Unit own, bool visible)
```

### ItemVisual
```csharp
static readonly string[] Effects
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
void Apply(string presetName, float seconds = 2f)
void ApplyImmediate(MapSkyPreset preset)
void CollectReferences()
void Configure(Light sunLight, MapSkyPreset[] skyPresets, MapSky.GlowEntry[] nightGlowEntries, string startPreset = "day")
```

### MapWorld
```csharp
const string ArenaZone = "arena"
const float CityOccluderMarginUnits = 500f
const float FadeHoldSeconds = 0.12f
const float FadeInSpeed = 5.5f
const float FadeOutSpeed = 10f
const float FadedAlpha = 0.22f
const float MinOccluderHeightMeters = 2.2f
const float OccluderCheckInterval = 0.033f
const float OccluderPadMeters = 0.12f
const float RayMaxUnits = 12000f
const float RaySkySkipCeilingUnits = 950f
const float RayStepUnits = 24f
const float ViewInsetBottom = 260f
const float ViewInsetSide = 420f
const float ViewInsetTop = 300f
const float ViewSoft = 320f
Transform ArenaBase { get; }
Transform CityDress { get; }
MapMetadata Metadata { get; }
MapNavGrid Nav { get; }
TextAsset NavAsset { get; set; }
Transform OutskirtsPort { get; }
Transform Relief { get; }
Transform River { get; }
string ShownZone { get; }
Transform SpawnsRoot { get; }
Transform StreetLamps { get; }
Transform Trees { get; }
Transform ZonesExtra { get; }
Vector3 ClampFocus(Vector3 focusWorld)
void Configure(TextAsset navBytes, MapMetadata meta, Transform arenaBaseRoot, Transform reliefRoot, Transform riverRoot, Transform cityDressRoot, Transform treesRoot, Transform outskirtsPortRoot, Transform zonesExtraRoot, Transform streetLampsRoot, Transform spawns)
float GroundHeightSim(float simX, float simY)
float GroundHeightWorld(float worldX, float worldZ)
bool RayGround(Ray ray, out Vector2 simPoint)
void ReloadNav()
void ShowZone(string zoneName)
Vector3 SoftenFocus(Vector3 focusWorld)
bool TryGetSpawn(int team, int slotIndex, out Vector2 simPos)
bool TryGetTeamSpawnCenter(int team, out Vector2 center)
void UpdateView(Vector3 camPos, Vector3 watchedWorld, bool hasHero, float dt)
```

### MatchMenu
```csharp
void RefreshKeyLabels()
void Show(bool show)
void Update(bool hideToggle = false)
```

### PlayerInput
```csharp
static Key[] SlotKeys { get; }
int ArmedItemSlot { get; }
int ArmedSlot { get; }
bool ControllingMaster { get; }
int InspectedUnitId { get; }
bool IsAttackArmed { get; }
void InspectUnit(int unitId)
void QueueCommandOrder(Order order, bool continuous = false)
void SetControllingMaster(bool value)
void ToggleMasterControl()
bool TryClearInspect()
```

### ScoreboardPanel
```csharp
bool IsOpen { get; }
void AttachVictoryActions(VisualElement root)
bool Close()
void SetMinimalHud(bool minimal)
void Update(Simulation world, Simulation remote, Unit own, Keyboard kb, Mouse mouse, bool lobbyBlocking, out bool consumedWheel)
```

### UnitBars
```csharp
void Update(IPanel panel, Simulation world, Simulation remote, Unit own, UnitViews views)
```

### UnitViews
```csharp
double RemoteDelayMs { get; }
void ConsumeCallouts(List<CombatCallout> target)
Transform Drawn(int unitId, out bool hidden)
bool TryGetHudAnchor(int unitId, out Vector3 groundPosition, out Vector3 headPosition)
```

### VfxPlayer
```csharp
const float Wc3UnitScale = 0.65f
static bool HasActiveEffects { get; }
static void BindGlobals(RasterCommandBuffer cmd, in VfxPlayer.CameraGlobals g)
static bool CameraWantsSceneColor(Camera camera)
static List<VfxPlayer.DrawCall> Collect(Camera camera, out VfxPlayer.CameraGlobals globals)
static VfxPlayer.BladeRibbon CreateBladeRibbon(Transform bladeBase, Transform bladeTip, string texturePath = "textures/ribbonblur1", float lifeSpan = 0.25f, float emissionRate = 50f, float alpha = 0.6f, float baseLerp = 0.08f, float tipLerp = 1f)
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
void SetSequence(int index)
void Stop()
```

### ViewClock
```csharp
static void ApplyBulletTimeAudio(AudioSource primary, AudioSource secondary, AudioLowPassFilter lowPass, float unitTimeScale)
static float EffectiveAudioPitch(float unitTimeScale)
static float EffectiveLowPassCutoff(float unitTimeScale, out bool active)
static void ResetMapShaderClock()
static float ScaledCrossFade(float baseFade, float unitTimeScale)
static void StepMapShaderClock(float deltaTime, float globalTimeScale, bool paused)
```

### WorldScale
```csharp
const float MetersPerUnit = 0.01f
static float GroundY(float worldX, float worldZ)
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
```

### MdxInstance
```csharp
string ActiveSequenceName { get; }
int LiveParticleCount { get; }
float Scale { get; set; }
void BreakRibbons()
void EndCap()
void Fill(in RenderView camera, float effectAlpha, ref Wc3Vertex[] vertices, ref int vertexCount, List<Wc3DrawCommand> draws)
void Reset(int seed)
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

### ParticleSystem
```csharp
const int MaxControlPoints = 64
int FreeSlots { get; }
bool IsFinished { get; }
ParticleSystem Root { get; }
void AddParticle(float creationTime)
IEnumerable<ParticleSystem> ChildrenInGroup(int groupId)
void ClearControlPointModels()
ControlPoint ControlPoint(int index)
float ControlPointChangeTime(int index)
Vector3 ControlPointPositionAt(int index, float time)
Matrix4x4 ControlPointTransformAt(int index, float time)
void EndCap()
bool HasFinishedEmitting(bool emissionEndIsEnough, bool includeChildren)
bool IsControlPointSet(int index)
bool IsUnwritten(Field f)
float NormalizedAge(int i)
float ParticleAge(int i)
int ParticleId(int i)
int ParticleNumber(int index)
ControlPoint PreviousControlPoint(int index)
void Reset(int seed)
void Restart()
void SetControlPoint(int index, ControlPoint cp)
void SetControlPointDirection(int index, Vector3 direction)
void SetControlPointModel(int index, IParticleModel model, IParticleModelObject modelObject)
void SetControlPointOrientation(int index, Vector3 forward, Vector3 left, Vector3 up)
void SetControlPointPosition(int index, Vector3 position)
void SetGroundHeight(Func<float, float, float> lookup)
int SpawnIndex(int index)
T State<T>(object owner)
void Step(float frameTime)
float StepFraction(float time)
```

### ParticleSystemDefinition
```csharp
static readonly string[] FunctionLists
const int ParticleCeiling = 20000
void ApplyConstants(ParticleBuffer b)
void ResolveModels(Func<string, IParticleModel> load)
void ResolveSheets(Func<string, SpriteSheet> sheetOf)
```
