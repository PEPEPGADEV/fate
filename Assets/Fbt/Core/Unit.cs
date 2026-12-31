using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Independent per-unit time channels matching Lua SimulationClock TIME_CHANNELS.</summary>
    public enum TimeChannel : byte
    {
        Cast = 0,
        Dash = 1,
        Cooldown = 2,
        Projectile = 3,
        Animation = 4,
    }

    public sealed class Unit
    {
        public const int TimeChannelCount = 5;
        public const int MaxBufferedOrders = 2;

        internal readonly ModifierList modifiers;
        internal readonly List<Ability> abilities = new List<Ability>();
        internal readonly List<Vector2> moveWaypoints = new List<Vector2>();
        internal long lastPathfindTick = -1;
        internal readonly ItemSlot[] inventory = new ItemSlot[ItemCatalog.TotalSlotCount];
        internal readonly ItemCooldownArray itemCooldowns;
        internal ulong activeItemCooldownMask;
        internal readonly float[] channelScales = { 1f, 1f, 1f, 1f, 1f };
        internal readonly List<Order> bufferedOrders = new List<Order>(MaxBufferedOrders);
        internal readonly List<double> bufferedViewTicks = new List<double>(MaxBufferedOrders);
        internal Simulation ownerSim;
        internal bool hasHeightAbility;
        internal bool hasCrossUnitHeightAbility;
        internal bool hasProjectileSpeedModifier;
        internal bool hasSpatialBarrier;
        internal bool hasMapPropImpactListener;
        internal bool hasDynamicTerrain;
        internal bool hasVisionIsolation;
        internal bool hasPropClutterAbility;
        internal bool hasAttackClockCaptor;
        internal bool hasFirstPersonAbility;
        internal bool hasFreePathingAbility;
        internal bool hasCamoAbility;
        internal bool hasHiddenFromMapAbility;
        internal bool hasMoveSpeedAbility;
        internal bool hasSlowImmunityAbility;
        internal bool hasKnockbackBlocker;
        internal bool hasTeamVisionSpots;
        internal bool hasTrueSightAbility;
        internal bool hasTargetRevealAbility;
        internal bool hasVisionModifierAbility;
        internal bool hasComboProtectedAbility;
        internal bool hasComboAnchoredAbility;
        internal bool hasPassiveStatsAbility;
        internal bool hasPersistentInvisAbility;
        internal bool hasIgnoresTrueSightAbility;
        internal bool hasHidesHealthAbility;
        internal bool hasDirectOnlyAbility;
        internal bool hasBlocksActionsAbility;
        internal bool hasIgnoresStunActiveAbility;
        internal bool hasSharesOwnerHealthAbility;
        internal bool hasOverflowAbilities;
        internal uint stepAlwaysMask;
        internal uint stepWhileDeadMask;
        internal uint stepAbilityMask;
        internal uint stepPostTurnMask;
        internal uint followAfterDashesMask;
        internal uint selfHeightAbilityMask;
        internal uint ticksCooldownWhileDeadMask;
        internal uint knockbackBlockerMask;
        internal int postCooldownModifierCount;
        internal int cooldownTickRateModCount;
        internal float CachedCooldownTimeScale = 1f;
        internal float cachedModTimeScaleFactor = 1f;
        internal float cachedCdModFactor = 1f;
        internal bool hasGlobalTimeSlow;
        DashState cachedDash;
        DashState cachedDashAlt;
        internal DashState finishingDash;
        bool useAltDash;
        KnockbackState cachedKnockback;
        Vector2? moveTarget;
        float baseTimeScale = 1f;
        float effectiveTimeScale = 1f;

        internal Unit(int id, int team, Vector2 position, float maxHealth, float moveSpeed, string loadout)
        {
            modifiers = new ModifierList(this);
            itemCooldowns = new ItemCooldownArray(this, (int)ItemCatalog.MaxItemId + 1);
            Id = id;
            Team = team;
            Loadout = loadout;
            Position = position;
            BaseMaxHealth = maxHealth;
            Health = maxHealth;
            MoveSpeed = moveSpeed;
            for (int i = 0; i < history.Length; i++) history[i] = position;
        }

        /// <summary>
        /// Netcode (lag compensation): how many server ticks in the past this unit's player saw the others when
        /// its last input left, 0..<see cref="Simulation.MaxRewindTicks"/>. Its hits test targets there.
        /// </summary>
        public float ViewLag { get; internal set; }
        /// <summary>Server only: how many ticks old the picture was on which this unit's player gave its last order, 0..<see cref="Simulation.MaxPressLag"/>.</summary>
        internal float PressLag;
        // Position at the end of each recent tick, indexed by tick modulo the length (Simulation.SeenPosition).
        internal readonly Vector2[] history = new Vector2[Simulation.HistoryLength];

        public int Id { get; }
        public int Team { get; }
        /// <summary>True while this unit is participating in a Free-For-All round event (e.g. Round 10 Tohno Mansion).</summary>
        public bool InFreeForAll => ownerSim != null && ownerSim.IsFreeForAll;
        public UnitKind Kind { get; internal set; }
        public int OwnerUnitId { get; internal set; } = -1;
        public int MasterUnitId { get; internal set; } = -1;
        public MasterState MasterState { get; internal set; }
        public int MasterMana { get; set; }
        public int MasterMaxMana { get; set; }
        public bool MasterUpgraded { get; set; }
        public bool MasterEmpowered { get; set; }
        public bool MasterIsLenCat { get; internal set; }
        public bool MasterCastFacingLocked { get; internal set; }
        public bool MasterDirectFacingMove { get; internal set; }
        public int Gold { get; set; }
        public int GrailShards { get; set; }
        public byte GrailBoonsMask { get; internal set; }
        public ushort TalentMask { get; internal set; }
        public int WhiteTalentCurrency { get; internal set; }
        public int YellowTalentCurrency { get; internal set; }
        public int RedTalentCurrency { get; internal set; }
        public TrainingLevelMode TrainingLevelMode { get; internal set; }
        public byte LostRoundWhiteTalentsGranted { get; internal set; }
        public bool GrailYellowTalentGranted { get; internal set; }
        public int TotalTalentCurrency => WhiteTalentCurrency + YellowTalentCurrency + RedTalentCurrency;
        public ushort Kills { get; internal set; }
        public ushort Deaths { get; internal set; }
        public ushort Assists { get; internal set; }
        public float RoundDamageDealt { get; internal set; }
        public float TotalDamageDealt { get; internal set; }
        public float ZoneContestSeconds { get; internal set; }
        public long LastDamagedTick { get; internal set; } = -1;
        internal int LastDamageSourceHeroId = -1;
        internal int LastDamageAbilityCode = -1;
        internal readonly Dictionary<int, long> recentDamageTicks = new Dictionary<int, long>();
        public DeathRecap DeathRecap { get; } = new DeathRecap();
        internal readonly List<DeathRecapEntry> rollingDamageLog = new List<DeathRecapEntry>(16);
        internal long rollingDamageFirstTick = -1;
        internal float rollingBarrierAbsorbed;
        internal int rollingLastEntryIndex = -1;
        internal int nextDeathRecapId;
        public bool RoundRevivePending { get; set; }
        public int AttackWardId { get; internal set; } = -1;
        public float WardAttackCooldown { get; internal set; }
        public float AttackSwingRemaining { get; internal set; }
        public long LastAttackTick { get; internal set; } = -1;
        public int PendingItemSlot { get; internal set; } = -1;
        public ItemId PendingItemId { get; internal set; }
        public Vector2 PendingItemPoint { get; internal set; }
        public int PendingItemTargetId { get; internal set; } = -1;
        public bool HasPendingItem => PendingItemSlot >= 0;
        public int PendingCastAbilityIndex { get; internal set; } = -1;
        public int PendingCastTargetId { get; internal set; } = -1;
        public bool PendingCastIsVector { get; internal set; }
        public Vector2 PendingCastVectorOffset { get; internal set; }
        public float PendingCastAngle { get; internal set; }
        public bool HasPendingCast => PendingCastAbilityIndex >= 0;

        internal void ClearPendingItem()
        {
            PendingItemSlot = -1;
            PendingItemId = ItemId.None;
            PendingItemPoint = default;
            PendingItemTargetId = -1;
        }

        internal void ClearRollingDamageLog()
        {
            rollingDamageLog.Clear();
            rollingDamageFirstTick = -1;
            rollingBarrierAbsorbed = 0f;
            rollingLastEntryIndex = -1;
        }

        internal void ClearDeathRecap()
        {
            bool hadData = DeathRecap.DeathId != 0;
            ClearRollingDamageLog();
            DeathRecap.Clear();
            nextDeathRecapId = 0;
            if (hadData) ownerSim?.NotifyDeathRecapChanged();
        }

        internal void RecordIncomingDamage(
            int attackerHeroId,
            DeathRecapSourceKind sourceKind,
            short sourceIndex,
            DeathRecapDamageType damageType,
            float dealt,
            float barrierAbsorbed,
            long tick)
        {
            if (dealt <= 0f) return;

            if (rollingDamageFirstTick < 0) rollingDamageFirstTick = tick;
            if (barrierAbsorbed > 0f) rollingBarrierAbsorbed += barrierAbsorbed;

            for (int i = 0; i < rollingDamageLog.Count; i++)
            {
                var existing = rollingDamageLog[i];
                if (existing.AttackerHeroId == attackerHeroId
                    && existing.SourceKind == sourceKind
                    && existing.SourceIndex == sourceIndex
                    && existing.DamageType == damageType)
                {
                    existing.Damage += dealt;
                    if (existing.Hits < ushort.MaxValue) existing.Hits++;
                    rollingDamageLog[i] = existing;
                    rollingLastEntryIndex = i;
                    return;
                }
            }

            rollingLastEntryIndex = rollingDamageLog.Count;
            rollingDamageLog.Add(new DeathRecapEntry
            {
                AttackerHeroId = attackerHeroId,
                SourceKind = sourceKind,
                SourceIndex = sourceIndex,
                DamageType = damageType,
                Hits = 1,
                Damage = dealt,
                KillingBlow = false,
            });
        }

        internal void FreezeDeathRecap(int killerHeroId, long tick, bool clearRollingLog = true)
        {
            int nextId = ++nextDeathRecapId;
            if (nextId <= 0) nextId = nextDeathRecapId = 1;
            float duration = rollingDamageFirstTick >= 0 && tick >= rollingDamageFirstTick
                ? (tick - rollingDamageFirstTick) * Simulation.TickDt
                : 0f;
            DeathRecap.SetFromRolling(
                nextId,
                killerHeroId,
                duration,
                rollingBarrierAbsorbed,
                rollingDamageLog,
                rollingLastEntryIndex);
            if (clearRollingLog) ClearRollingDamageLog();
            ownerSim?.NotifyDeathRecapChanged();
        }

        internal void ClearPendingCast()
        {
            PendingCastAbilityIndex = -1;
            PendingCastTargetId = -1;
            PendingCastIsVector = false;
            PendingCastVectorOffset = default;
            PendingCastAngle = 0f;
        }
        public ReadOnlySpan<ItemSlot> Inventory => inventory;
        internal void ClearItemCooldowns() => itemCooldowns.Clear();
        internal void RebuildActiveItemCooldownMask() => itemCooldowns.RebuildMask();
        internal void RebuildModifierCaches()
        {
            int postCd = 0;
            int cdRate = 0;
            for (int i = 0; i < modifiers.Count; i++)
            {
                var m = modifiers[i];
                m.IsAttached = true;
                byte caps = GetModifierOverrideCaps(m.GetType());
                if ((caps & ModCapStepPostCooldown) != 0) postCd++;
                if ((caps & ModCapCooldownTickRate) != 0) cdRate++;
            }
            postCooldownModifierCount = postCd;
            cooldownTickRateModCount = cdRate;
            RefreshCooldownTimeScale();
        }
        public bool IsHiddenByItem => modifiers.Count > 0 && VanishStepModifier.Of(this)?.Hidden == true;
        public bool IsHiddenFromMap
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    var m = modifiers[i];
                    if (m.HidesFromMap || (m is VanishStepModifier v && v.Hidden)) return true;
                }
                if (hasHiddenFromMapAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i].IsHiddenFromMapActive(this)) return true;
                }
                return false;
            }
        }
        public bool SharesOwnerHealth
        {
            get
            {
                if (!hasSharesOwnerHealthAbility) return false;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].SharesOwnerHealth) return true;
                return false;
            }
        }
        public bool AppearsDeadToEnemies
        {
            get
            {
                if (!IsAlive) return false;
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].FakesDeathToEnemies) return true;
                return false;
            }
        }
        public bool HasBlackMarketGuard => BlackMarketGuardModifier.Of(this) != null;

        public bool HasGrailBoon(int boon) =>
            boon >= 1 && boon <= RoundState.GrailBoonCount && (GrailBoonsMask & (1 << (boon - 1))) != 0;

        public bool HasTalent(int index) =>
            index >= 0 && index < TalentCatalog.TotalCount && (TalentMask & (1 << index)) != 0;

        public int GetTalentCurrency(TalentTier tier) => tier switch
        {
            TalentTier.White => WhiteTalentCurrency,
            TalentTier.Yellow => YellowTalentCurrency,
            TalentTier.Red => RedTalentCurrency,
            _ => 0,
        };

        internal void SetTalentCurrency(TalentTier tier, int value)
        {
            int clamped = Math.Clamp(value, 0, TalentCatalog.MaxCurrency);
            switch (tier)
            {
                case TalentTier.White: WhiteTalentCurrency = clamped; break;
                case TalentTier.Yellow: YellowTalentCurrency = clamped; break;
                case TalentTier.Red: RedTalentCurrency = clamped; break;
            }
        }

        internal void ClearTalents()
        {
            TalentMask = 0;
            WhiteTalentCurrency = 0;
            YellowTalentCurrency = 0;
            RedTalentCurrency = 0;
            LostRoundWhiteTalentsGranted = 0;
            GrailYellowTalentGranted = false;
        }

        public bool HasItem(ItemId id) => FindItemSlot(id) >= 0;

        public int FindItemSlot(ItemId id)
        {
            if (id == ItemId.None) return -1;
            for (int i = 0; i < inventory.Length; i++)
                if (inventory[i].Id == id) return i;
            return -1;
        }

        public int FindOpenSlot(bool includeStash)
        {
            int limit = includeStash ? ItemCatalog.TotalSlotCount : ItemCatalog.MainSlotCount;
            for (int i = 0; i < limit; i++)
                if (inventory[i].IsEmpty) return i;
            return -1;
        }

        public int FindOpenStashSlot()
        {
            for (int i = ItemCatalog.MainSlotCount; i < ItemCatalog.TotalSlotCount; i++)
                if (inventory[i].IsEmpty) return i;
            return -1;
        }

        public T FindAbility<T>() where T : Ability
        {
            for (int i = 0; i < abilities.Count; i++)
                if (abilities[i] is T found) return found;
            return null;
        }

        public T FindModifier<T>() where T : Modifier
        {
            for (int i = 0; i < modifiers.Count; i++)
                if (modifiers[i] is T found) return found;
            return null;
        }

        /// <summary>Key in <see cref="Loadouts"/>, or null.</summary>
        public string Loadout { get; private set; }
        internal void SetLoadout(string loadout) => Loadout = loadout;
        public Vector2 Position { get; internal set; }
        public float BaseMaxHealth { get; internal set; }
        public float MaxHealth
        {
            get
            {
                float bonus = 0f;
                if (hasPassiveStatsAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps) bonus += ps.MaxHealthBonus(this);
                }
                return Math.Max(1f, BaseMaxHealth + bonus);
            }
            internal set => BaseMaxHealth = value;
        }
        float health;
        bool corpseDevoured;
        public float Health
        {
            get => health;
            internal set
            {
                health = value;
                if (value > 0f) corpseDevoured = false;
                else if (bufferedOrders.Count > 0) ClearBufferedOrders();
            }
        }
        /// <summary>True after this dead hero's corpse has been devoured (e.g. Dark Sakura R); clears automatically on revive.</summary>
        public bool CorpseDevoured
        {
            get => corpseDevoured && !IsAlive;
            internal set => corpseDevoured = value;
        }
        public bool IsAlive => health > 0f;
        public bool IsTargetable =>
            IsAlive && Kind != UnitKind.Summon && Kind != UnitKind.Ward && !IsHiddenFromMap
            && (Kind != UnitKind.Master || MasterState == MasterState.Active || MasterState == MasterState.LenLastStand);
        public bool HasFreePathing
        {
            get
            {
                if (hasFreePathingAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i].GrantsFreePathingActive(this)) return true;
                }
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].GrantsFreePathing) return true;
                return false;
            }
        }
        public bool HasUnitCollision =>
            IsAlive && (Kind == UnitKind.Hero || IsCorruptedHero || (Kind == UnitKind.Master && MasterState == MasterState.Active))
            && !IsHiddenFromMap && !IsComboProtected && !HasFreePathing && !IsCamouflaged;
        public bool IsProtected => ProtectionModifier.Of(this) != null || IsHiddenFromMap || HasProtectionModifier;

        bool HasProtectionModifier
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].GrantsProtection) return true;
                return false;
            }
        }
        /// <summary>True while any active modifier prevents this unit from activating ground/world proximity objects (Strashilka, Squash, Hitogami Rat, traps, electrified props, dagger wires).</summary>
        public bool IgnoresGroundObjectTriggers
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].IgnoresGroundObjectTriggers) return true;
                return false;
            }
        }
        public bool IsAnchored =>
            IsComboAnchored || HasAnchorModifier || (Kind == UnitKind.Master && MasterState != MasterState.Active);

        bool HasAnchorModifier
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].Anchors) return true;
                return false;
            }
        }
        public bool IsDirectOnly
        {
            get
            {
                if (Kind == UnitKind.Master && MasterState == MasterState.LenLastStand) return true;
                if (!hasDirectOnlyAbility) return false;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].IsDirectOnlyActive(this)) return true;
                return false;
            }
        }
        public Ability DirectOnlySourceAbility
        {
            get
            {
                if (!hasDirectOnlyAbility) return null;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].IsDirectOnlyActive(this)) return abilities[i];
                return null;
            }
        }
        public bool IsComboProtected
        {
            get
            {
                if (hasComboProtectedAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i].IsComboProtectedActive(this)) return true;
                }
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].GrantsComboProtection) return true;
                return false;
            }
        }
        public Ability ComboProtectedSourceAbility
        {
            get
            {
                if (!hasComboProtectedAbility) return null;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].IsComboProtectedActive(this)) return abilities[i];
                return null;
            }
        }
        public bool PausesDefeatTimer
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].PausesDefeatTimer(this)) return true;
                return false;
            }
        }
        public bool BlocksRoundEnd
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].BlocksRoundEnd(this)) return true;
                return false;
            }
        }
        internal void SyncRoundRevivePending()
        {
            if (DanteClockModifier.Of(this) != null)
            {
                RoundRevivePending = true;
                return;
            }
            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i].HasPendingRoundRevive(this))
                {
                    RoundRevivePending = true;
                    return;
                }
            }
            RoundRevivePending = false;
        }
        /// <summary>True while a combo window anchors the unit against stun and forced movement (modifier_combo_window).</summary>
        public bool IsComboAnchored
        {
            get
            {
                if (!hasComboAnchoredAbility) return false;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].IsComboAnchoredActive(this)) return true;
                return false;
            }
        }
        public bool CanInspectEnemies
        {
            get
            {
                if (!ArePassivesDisabled)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IEnemyInspectionPassive) return true;
                }
                return ownerSim != null && ownerSim.HasTeamSharedEnemyInspection(Team, this);
            }
        }
        public bool CanSeeEnemyGold
        {
            get
            {
                if (!ArePassivesDisabled)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IEnemyInspectionPassive p && p.RevealsEnemyGold(this)) return true;
                }
                return ownerSim != null && ownerSim.HasTeamSharedEnemyGold(Team, this);
            }
        }
        public bool GrantsEnemyFogVision
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].GrantsEnemyFogVisionActive(this)) return true;
                return false;
            }
        }
        public bool RevealsOwnerToEnemies
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].RevealsOwnerToEnemiesActive(this)) return true;
                return false;
            }
        }
        // shortcut: no healing abilities exist yet; expose the Lua GetDisableHealing flag for future healers.
        public bool HealingDisabled
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].DisablesHealing) return true;
                return false;
            }
        }
        public float HealingMultiplier
        {
            get
            {
                if (!hasPassiveStatsAbility) return 1f;
                float pct = 0f;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i] is IPassiveStatsAbility ps) pct += ps.HealingEfficiencyPercent(this);
                return Math.Max(0f, 1f + pct / 100f);
            }
        }
        public float BaseMagicResistance { get; internal set; }
        public float MagicResistance
        {
            get
            {
                float mr = BaseMagicResistance;
                if (hasPassiveStatsAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                    {
                        if (abilities[i] is IPassiveStatsAbility ps)
                        {
                            if (ps.ForcesZeroMagicResistance(this)) return 0f;
                            mr += ps.MagicResistanceBonus(this);
                        }
                    }
                }
                for (int i = 0; i < modifiers.Count; i++)
                    mr += modifiers[i].MagicResistanceBonus;
                return Math.Clamp(mr, -1f, 0.99f);
            }
            internal set => BaseMagicResistance = value;
        }
        public float BaseStrength { get; set; }
        public float BaseIntelligence { get; set; }
        /// <summary>Default move speed cap for standard heroes (overridden by absolute speed modifiers or <see cref="Modifier.MoveSpeedCap"/>).</summary>
        public const float DefaultMoveSpeedCap = 550f;
        /// <summary>Base distance per simulated second.</summary>
        public float MoveSpeed { get; set; }
        public float HullRadius { get; set; } = Simulation.HullRadius;
        /// <summary>Extra combat hitbox radius beyond the default <see cref="Simulation.HullRadius"/> (0 for standard heroes).</summary>
        public float ExtraHullRadius => MathF.Max(0f, HullRadius - Simulation.HullRadius);
        /// <summary>Speed the unit walks at: the highest modifier absolute speed, else <see cref="MoveSpeed"/> clamped to the active speed cap.</summary>
        public float CurrentMoveSpeed
        {
            get
            {
                bool ignoreSlows = false;
                if (hasSlowImmunityAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i].IgnoresMoveSpeedSlowsActive(this)) { ignoreSlows = true; break; }
                }
                for (int i = 0; i < modifiers.Count && !ignoreSlows; i++)
                    if (modifiers[i].IgnoresMoveSpeedSlows) { ignoreSlows = true; break; }
                float absolute = -1f, flat = 0f, percent = 0f;
                float cap = Math.Max(DefaultMoveSpeedCap, MoveSpeed);
                float hardCap = -1f;
                if (hasMoveSpeedAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                    {
                        if (abilities[i] is IPassiveStatsAbility ps)
                        {
                            float bonus = ps.MoveSpeedBonus(this);
                            if (!ignoreSlows || bonus > 0f) flat += bonus;
                            float abCap = ps.MoveSpeedCap(this);
                            if (abCap > cap) cap = abCap;
                        }
                    }
                }
                foreach (var m in modifiers)
                {
                    absolute = Math.Max(absolute, m.MoveSpeedAbsolute);
                    if (!ignoreSlows || m.MoveSpeedBonus > 0f) flat += m.MoveSpeedBonus;
                    if (!ignoreSlows || m.MoveSpeedPercent > 0f) percent += m.MoveSpeedPercent;
                    if (m.MoveSpeedCap > cap) cap = m.MoveSpeedCap;
                    float hc = m.MoveSpeedHardCap;
                    if (hc >= 0f && (hardCap < 0f || hc < hardCap)) hardCap = hc;
                }
                float normal = Math.Clamp((MoveSpeed + flat) * Math.Max(0f, 1f + percent / 100f), 0f, cap);
                float result = absolute >= 0f ? (ignoreSlows ? Math.Max(absolute, normal) : absolute) : normal;
                if (hardCap >= 0f) result = Math.Min(result, hardCap);
                return result;

            }
        }
        // Percent turn slows never change cast or dash speeds.
        public float CurrentTurnRate
        {
            get
            {
                float percent = 0f;
                foreach (var m in modifiers) percent += m.TurnRatePercent;
                return TurnRate * Math.Max(0f, 1f + percent / 100f);
            }
        }

        /// <summary>Multiplicative factor on this unit's dash speed from modifiers (clamped to >= 0.05).</summary>
        public float DashSpeedMultiplier
        {
            get
            {
                float percent = 0f;
                for (int i = 0; i < modifiers.Count; i++) percent += modifiers[i].DashSpeedPercent;
                return Math.Max(0.05f, 1f + percent / 100f);
            }
        }

        /// <summary>Unmodified per-unit clock scale before global time slows.</summary>
        public float BaseTimeScale
        {
            get => baseTimeScale;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Time scale must be finite.");
                baseTimeScale = Math.Max(value, 0.0001f);
            }
        }

        /// <summary>Effective speed of this unit's clock; scales movement, casts, cooldowns and modifier lifetimes.</summary>
        public float TimeScale
        {
            get => effectiveTimeScale;
            set
            {
                BaseTimeScale = value;
                SetEffectiveTimeScale(baseTimeScale);
            }
        }

        internal void SetEffectiveTimeScale(float value)
        {
            effectiveTimeScale = Math.Max(value, 0.0001f);
            CachedCooldownTimeScale = Math.Max(0.0001f, effectiveTimeScale * channelScales[(int)TimeChannel.Cooldown] * cachedCdModFactor);
        }

        internal void RefreshCooldownTimeScale()
        {
            float cdFactor = 1f;
            if (cooldownTickRateModCount > 0)
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    float c = modifiers[i].CooldownTickRateMultiplier;
                    if (c != 1f) cdFactor *= Math.Max(0.01f, c);
                }
            }
            cachedCdModFactor = cdFactor;
            CachedCooldownTimeScale = Math.Max(0.0001f, effectiveTimeScale * channelScales[(int)TimeChannel.Cooldown] * cdFactor);
        }

        internal float ModifierTimeScaleFactor()
        {
            float factor = 1f;
            for (int i = 0; i < modifiers.Count; i++)
            {
                float f = modifiers[i].UnitTimeScaleFactor;
                if (f != 1f) factor *= Math.Max(0.0001f, f);
            }
            return factor;
        }

        /// <summary>Per-channel clock multiplier on top of <see cref="TimeScale"/> (Lua SimulationClock:SetUnitMultiplier).</summary>
        public float GetChannelMultiplier(TimeChannel channel) =>
            (uint)channel < TimeChannelCount ? channelScales[(int)channel] : 1f;

        public void SetChannelMultiplier(TimeChannel channel, float multiplier)
        {
            if ((uint)channel >= TimeChannelCount) return;
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier))
                throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier, "Channel multiplier must be finite.");
            channelScales[(int)channel] = Math.Max(multiplier, 0.0001f);
            if (channel == TimeChannel.Cooldown)
                CachedCooldownTimeScale = Math.Max(0.0001f, effectiveTimeScale * channelScales[(int)TimeChannel.Cooldown] * cachedCdModFactor);
        }

        public void ClearChannelMultiplier(TimeChannel channel)
        {
            if ((uint)channel < TimeChannelCount)
            {
                channelScales[(int)channel] = 1f;
                if (channel == TimeChannel.Cooldown)
                    CachedCooldownTimeScale = Math.Max(0.0001f, effectiveTimeScale * cachedCdModFactor);
            }
        }

        public void ClearAllChannelMultipliers()
        {
            for (int i = 0; i < TimeChannelCount; i++) channelScales[i] = 1f;
            CachedCooldownTimeScale = Math.Max(0.0001f, effectiveTimeScale * cachedCdModFactor);
        }

        public float TimeScaleFor(TimeChannel channel)
        {
            float scale = effectiveTimeScale * GetChannelMultiplier(channel);
            if (channel == TimeChannel.Cooldown)
            {
                if (cooldownTickRateModCount == 0)
                    return Math.Max(0.0001f, scale);
                for (int i = 0; i < modifiers.Count; i++)
                {
                    float m = modifiers[i].CooldownTickRateMultiplier;
                    if (m != 1f) scale *= Math.Max(0.01f, m);
                }
            }
            else if (channel == TimeChannel.Cast)
            {
                float pct = 0f;
                for (int i = 0; i < modifiers.Count; i++) pct += modifiers[i].CastSpeedPercent;
                if (pct != 0f) scale *= Math.Clamp(1f + pct / 100f, 0.1f, 3f);
            }
            return Math.Max(0.0001f, scale);
        }

        /// <summary>Two-slot FIFO order buffer (Lua AbilityOrderBuffer) replayed when casts, dashes, or soft locks finish.</summary>
        public IReadOnlyList<Order> BufferedOrders => bufferedOrders;
        public int BufferedOrderCount => bufferedOrders.Count;

        internal void BufferOrder(Order order, double viewTick = -1.0)
        {
            if (!IsAlive) return;
            while (bufferedViewTicks.Count < bufferedOrders.Count) bufferedViewTicks.Add(-1.0);
            if (order.IsDirectionalMove)
            {
                for (int i = bufferedOrders.Count - 1; i >= 0; i--)
                {
                    if (bufferedOrders[i].IsDirectionalMove)
                    {
                        bufferedOrders[i] = order;
                        bufferedViewTicks[i] = viewTick;
                        return;
                    }
                }
                if (bufferedOrders.Count >= MaxBufferedOrders) return;
                bufferedOrders.Add(order);
                bufferedViewTicks.Add(viewTick);
                return;
            }
            if (bufferedOrders.Count >= MaxBufferedOrders)
            {
                int dirIdx = -1;
                for (int i = 0; i < bufferedOrders.Count; i++)
                {
                    if (bufferedOrders[i].IsDirectionalMove) { dirIdx = i; break; }
                }
                RemoveBufferedOrderAt(dirIdx >= 0 ? dirIdx : 0);
            }
            bufferedOrders.Add(order);
            bufferedViewTicks.Add(viewTick);
        }

        internal void RemoveBufferedOrderAt(int index)
        {
            bufferedOrders.RemoveAt(index);
            if (index < bufferedViewTicks.Count) bufferedViewTicks.RemoveAt(index);
        }

        internal Order DequeueBufferedOrderAt(int index, out double viewTick)
        {
            var order = bufferedOrders[index];
            viewTick = index < bufferedViewTicks.Count ? bufferedViewTicks[index] : -1.0;
            RemoveBufferedOrderAt(index);
            return order;
        }

        internal void ClearBufferedOrders()
        {
            bufferedOrders.Clear();
            bufferedViewTicks.Clear();
        }

        /// <summary>Unit vector the unit faces; turns toward <see cref="FacingGoal"/> at <see cref="TurnRate"/>.</summary>
        public Vector2 Facing { get; internal set; } = Vector2.UnitX;
        public Vector2 FacingGoal { get; internal set; } = Vector2.UnitX;
        /// <summary>Dota MovementTurnRate: radians per 0.03 s.</summary>
        public float TurnRate { get; set; } = 0.6f;
        float PassiveAllStatsBonus
        {
            get
            {
                if (!hasPassiveStatsAbility) return 0f;
                float bonus = 0f;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i] is IPassiveStatsAbility ps) bonus += ps.AllStatsBonus(this);
                return bonus;
            }
        }

        /// <summary>Strength with modifier bonuses; scales strength-based Master abilities (Heracles).</summary>
        public float Strength
        {
            get
            {
                float v = BaseStrength + PassiveAllStatsBonus, pct = 0f;
                if (hasPassiveStatsAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps) v += ps.StrengthBonus(this);
                }
                foreach (var m in modifiers) { v += m.StrengthBonus; pct += m.AllStatsPercent; }
                return Math.Max(0f, v * Math.Max(0f, 1f + pct / 100f));
            }
        }
        /// <summary>Dota base agility (hero attribute).</summary>
        public float BaseAgility { get; set; }
        /// <summary>Agility with modifier bonuses; scales hero damage.</summary>
        public float Agility
        {
            get
            {
                float agility = BaseAgility + PassiveAllStatsBonus, pct = 0f;
                if (hasPassiveStatsAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps) agility += ps.AgilityBonus(this);
                }
                foreach (var m in modifiers) { agility += m.AgilityBonus; pct += m.AllStatsPercent; }
                return Math.Max(0f, agility * Math.Max(0f, 1f + pct / 100f));
            }
        }
        /// <summary>Intelligence with modifier bonuses; scales intelligence-based Master abilities (Kiritsugu, Rin).</summary>
        public float Intelligence
        {
            get
            {
                float v = BaseIntelligence + PassiveAllStatsBonus, pct = 0f;
                if (hasPassiveStatsAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps) v += ps.IntelligenceBonus(this);
                }
                foreach (var m in modifiers) { v += m.IntelligenceBonus; pct += m.AllStatsPercent; }
                return Math.Max(0f, v * Math.Max(0f, 1f + pct / 100f));
            }
        }
        /// <summary>Effective multiplier applied to newly started ability cooldowns (1.2 = +20% CD, 0.85 = 15% CDR).</summary>
        public float CooldownMultiplier
        {
            get
            {
                float pct = 0f;
                for (int i = 0; i < modifiers.Count; i++) pct += modifiers[i].CooldownPercent;
                return Math.Clamp(1f + pct / 100f, 0.1f, 3f);
            }
        }
        /// <summary>Simulated seconds of post-cast control lock left: no orders (Lua CustomControlLock).</summary>
        public float LockRemaining { get; internal set; }
        public KnockbackState Knockback { get; internal set; }
        /// <summary>Same-tick marker set while this unit is being moved by an enemy knockback or throw.</summary>
        internal long LastHostileForcedMoveTick { get; set; } = -1;
        /// <summary>Same-tick marker set when an allied damage interceptor fully absorbed an enemy hit on this unit.</summary>
        internal long AllyInterceptBlockTick { get; set; } = -1;
        /// <summary>Last cast start and completion, for the view (animation, effects): ability index and tick.</summary>
        public int LastCastAbility { get; internal set; } = -1;
        public long LastCastTick { get; internal set; } = -1;
        public int CastSeq { get; internal set; }
        public int LastExecuteAbility { get; internal set; } = -1;
        public long LastExecuteTick { get; internal set; } = -1;
        public int ExecuteSeq { get; internal set; }
        /// <summary>Last dash end: its ability, why, and the tick (view events, like the cast ticks).</summary>
        public int LastDashAbility { get; internal set; } = -1;
        public DashEnd LastDashEnd { get; internal set; }
        public long LastDashEndTick { get; internal set; } = -1;
        public int DashEndSeq { get; internal set; }
        /// <summary>Tick a defense last deflected this unit's dash (parry effect).</summary>
        public long LastParriedTick { get; internal set; } = -1;
        /// <summary>Tick of the last Combat Boost blink; the unit left <see cref="LastBlinkFrom"/>.</summary>
        public long LastBlinkTick { get; internal set; } = -1;
        public Vector2 LastBlinkFrom { get; internal set; }
        /// <summary>Tick of the last instant teleport (Command Seals, Master manifest/park, Len Swap).</summary>
        public long LastTeleportTick { get; internal set; } = -1;

        public Vector2? MoveTarget
        {
            get => moveTarget;
            internal set
            {
                moveTarget = value;
                if (!value.HasValue)
                {
                    moveWaypoints.Clear();
                    lastPathfindTick = -1;
                }
            }
        }
        public IReadOnlyList<Vector2> MoveWaypoints => moveWaypoints;
        public Ability Casting { get; internal set; }
        public CastTarget CastTarget { get; internal set; }
        /// <summary>Simulated seconds left on the current cast, on this unit's clock.</summary>
        public float CastRemaining { get; internal set; }
        public DashState Dash { get; internal set; }

        public IReadOnlyList<Modifier> Modifiers => modifiers;
        public IReadOnlyList<Ability> Abilities => abilities;

        public bool IsStunned
        {
            get
            {
                foreach (var m in modifiers)
                    if (m.Stuns) return true;
                return false;
            }
        }

        /// <summary>True when a root/airborne-lock modifier blocks walking and dash abilities without stunning.</summary>
        public bool IsRooted
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].Roots) return true;
                return false;
            }
        }

        public float MaxStunRemaining
        {
            get
            {
                float max = 0f;
                foreach (var m in modifiers)
                    if (m.Stuns && m.Remaining > max) max = m.Remaining;
                return max;
            }
        }

        public bool IsInvisible
        {
            get
            {
                foreach (var m in modifiers)
                    if (m is InvisibleModifier || m.GrantsUncancelableInvisibility) return true;
                if (hasPersistentInvisAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps && ps.GrantsPersistentInvisibility(this)) return true;
                }
                return false;
            }
        }

        /// <summary>True while an active modifier or passive ability shields this unit's invisibility from True Sight.</summary>
        public bool IgnoresTrueSight
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].IgnoresTrueSight) return true;
                if (hasIgnoresTrueSightAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps && ps.IgnoresTrueSight(this)) return true;
                }
                return false;
            }
        }

        /// <summary>Multiplier applied to item cooldowns started by this unit (e.g. 0.75 for 25% item CDR).</summary>
        public float ItemCooldownMultiplier
        {
            get
            {
                if (ArePassivesDisabled) return 1f;
                float pct = 0f;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i] is IPassiveStatsAbility ps)
                        pct += ps.ItemCooldownPercent(this);
                return pct > 0f ? Math.Clamp(1f - pct / 100f, 0.2f, 1f) : 1f;
            }
        }

        /// <summary>True while blended optically into the environment: physically visible without invisibility, unclickable/untargetable by unit-clicks, and free of unit collision.</summary>
        public bool IsCamouflaged
        {
            get
            {
                if (hasCamoAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps && ps.GrantsCamouflage(this)) return true;
                }
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].GrantsCamouflage) return true;
                return false;
            }
        }

        /// <summary>True when at least one active camouflage source also evades non-direct AoE/skillshots.</summary>
        public bool IsCamouflageDirectOnly
        {
            get
            {
                if (hasCamoAbility)
                {
                    for (int i = 0; i < abilities.Count; i++)
                        if (abilities[i] is IPassiveStatsAbility ps && ps.GrantsCamouflageDirectOnly(this)) return true;
                }
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].GrantsCamouflageDirectOnly) return true;
                return false;
            }
        }

        /// <summary>True when enemy viewers see a mystery '?' marker instead of this unit's health bar.</summary>
        public bool HidesHealthFromEnemies
        {
            get
            {
                if (!hasHidesHealthAbility) return false;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i] is IPassiveStatsAbility ps && ps.HidesHealthFromEnemies(this)) return true;
                return false;
            }
        }

        public bool IsSilenced
        {
            get
            {
                foreach (var m in modifiers)
                    if (m.Silences) return true;
                return false;
            }
        }

        public bool IsAbilityDisabled(int abilityIndex, Ability activeAbility = null)
        {
            if (abilityIndex < 0 && activeAbility != null)
                abilityIndex = abilities.IndexOf(activeAbility.CastFrom ?? activeAbility);
            if (abilityIndex < 0) return false;
            for (int i = 0; i < modifiers.Count; i++)
                if (modifiers[i].DisablesAbilitySlot(this, abilityIndex, activeAbility))
                    return true;
            return false;
        }

        public float GetAbilityDisabledRemaining(int abilityIndex, Ability activeAbility = null)
        {
            if (abilityIndex < 0 && activeAbility != null)
                abilityIndex = abilities.IndexOf(activeAbility.CastFrom ?? activeAbility);
            if (abilityIndex < 0) return 0f;
            float maxRem = 0f;
            for (int i = 0; i < modifiers.Count; i++)
            {
                float rem = modifiers[i].DisabledSlotRemaining(this, abilityIndex, activeAbility);
                if (rem > maxRem) maxRem = rem;
            }
            return maxRem;
        }

        public bool IsDisarmed
        {
            get
            {
                foreach (var m in modifiers)
                    if (m.Disarms) return true;
                return false;
            }
        }

        public bool ArePassivesDisabled
        {
            get
            {
                foreach (var m in modifiers)
                    if (m.DisablesPassives) return true;
                return false;
            }
        }

        public bool AreSealsRevoked
        {
            get
            {
                if (IsComboProtected || IsComboAnchored) return true;
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i] is RevokeModifier || modifiers[i].RevokesMasterAbilities) return true;
                return false;
            }
        }

        public bool IsTeleportLocked
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].DisablesTeleport) return true;
                return false;
            }
        }

        public bool AreMasterAbilitiesRevoked
        {
            get
            {
                if (IsComboProtected || IsComboAnchored) return true;
                for (int i = 0; i < modifiers.Count; i++)
                    if ((modifiers[i] is RevokeModifier r && r.BlocksMasterAbilities) || modifiers[i].RevokesMasterAbilities) return true;
                return false;
            }
        }

        public float OutgoingDamageMultiplier => OutgoingDamageMultiplierFor(null);

        public float OutgoingDamageMultiplierFor(Unit target) =>
            OutgoingDamageMultiplierFor(target, isDamageOverTime: false);

        internal float OutgoingDamageMultiplierFor(Unit target, bool isDamageOverTime, bool isItem = false)
        {
            float pct = 0f, factor = 1f;
            foreach (var m in modifiers)
            {
                if (isDamageOverTime && !m.AffectsDamageOverTime) continue;
                if (isItem && !m.OutgoingDamageAppliesToItems) continue;
                pct += m.OutgoingDamagePercent;
                factor *= m.OutgoingDamageFactor;
                if (target != null) factor *= m.OutgoingDamageFactorAgainst(target);
            }
            return Math.Max(0f, (1f + pct / 100f) * factor);
        }

        public float IncomingHealingMultiplier
        {
            get
            {
                float pct = 0f;
                foreach (var m in modifiers) pct += m.IncomingHealingReductionPercent;
                return Math.Clamp(1f - pct / 100f, 0f, 1f);
            }
        }

        public float BaseShopDiscountPercent
        {
            get
            {
                float pct = 0f;
                foreach (var m in modifiers) pct += m.BaseShopDiscountPercent;
                return Math.Clamp(pct, 0f, 90f);
            }
        }

        public bool PreventsMasterReturn
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].PreventsMasterReturn) return true;
                return false;
            }
        }

        public float IncomingDamageReduction
        {
            get
            {
                float pct = 0f;
                foreach (var m in modifiers) pct += m.IncomingDamageReductionPercent;
                return Math.Clamp(pct / 100f, 0f, 0.9f);
            }
        }

        public float IncomingDamageMultiplier => IncomingDamageMultiplierFor(null, null);

        public float IncomingDamageMultiplierFor(Unit source, Unit sourceHero = null)
        {
            float pct = 0f;
            float factor = 1f;
            for (int i = 0; i < modifiers.Count; i++)
            {
                var m = modifiers[i];
                pct += m.IncomingDamageAmpPercent;
                if (source != null) factor *= m.IncomingDamageFactorFrom(source, sourceHero);
            }
            if (hasPassiveStatsAbility)
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i] is IPassiveStatsAbility ps) pct += ps.IncomingDamageAmpPercent(this);
            }
            return Math.Max(0f, (1f + pct / 100f) * factor);
        }

        public float Barrier
        {
            get
            {
                float total = 0f;
                foreach (var m in modifiers) total += m.BarrierAmount;
                return Math.Max(0f, total);
            }
        }

        internal float BarrierFor(Unit source, bool isDamageOverTime = false, Vector2? attackTravel = null)
        {
            float total = 0f;
            for (int i = 0; i < modifiers.Count; i++)
                total += modifiers[i].BarrierAmountFor(this, source, isDamageOverTime, attackTravel);
            return Math.Max(0f, total);
        }

        public float MaxBarrier
        {
            get
            {
                float total = 0f;
                foreach (var m in modifiers) total += m.BarrierMaxAmount;
                return Math.Max(0f, total);
            }
        }

        public float DeferredDamage
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < modifiers.Count; i++) total += modifiers[i].DeferredDamageAmount;
                return Math.Max(0f, total);
            }
        }

        public float PoisonedHealth
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < modifiers.Count; i++) total += modifiers[i].PoisonedHealthAmount;
                return Math.Clamp(total, 0f, Math.Max(0f, Health));
            }
        }

        public float MaxHostileUnitTargetRange
        {
            get
            {
                float cap = -1f;
                for (int i = 0; i < modifiers.Count; i++)
                {
                    float mCap = modifiers[i].MaxHostileUnitTargetRange;
                    if (mCap > 0f && (cap <= 0f || mCap < cap)) cap = mCap;
                }
                if (!ArePassivesDisabled)
                {
                    for (int i = 0; i < abilities.Count; i++)
                    {
                        if (abilities[i] is IPassiveStatsAbility ps)
                        {
                            float aCap = ps.MaxHostileUnitTargetRange(this);
                            if (aCap > 0f && (cap <= 0f || aCap < cap)) cap = aCap;
                        }
                    }
                }
                return cap;
            }
        }

        internal float AbsorbBarrierDamage(float amount, Unit source = null, bool isDamageOverTime = false, Vector2? attackTravel = null, Simulation sim = null)
        {
            if (!(amount > 0f)) return 0f;
            float remaining = amount;
            for (int i = 0; i < modifiers.Count && remaining > 1e-4f; i++)
            {
                float absorbed = modifiers[i].AbsorbBarrier(sim, remaining, this, source, isDamageOverTime, attackTravel);
                if (absorbed > 0f) remaining -= absorbed;
            }
            return amount - remaining;
        }

        internal float RefundBarrierDamage(float amount)
        {
            if (!(amount > 0f)) return 0f;
            float remaining = amount;
            for (int i = 0; i < modifiers.Count && remaining > 1e-4f; i++)
            {
                float refunded = modifiers[i].RefundBarrier(remaining);
                if (refunded > 0f) remaining -= refunded;
            }
            for (int i = 0; i < abilities.Count && remaining > 1e-4f; i++)
            {
                float refunded = abilities[i].RefundBarrierCharge(this, remaining);
                if (refunded > 0f) remaining -= refunded;
            }
            return amount - remaining;
        }

        public float ResourceGainMultiplier
        {
            get
            {
                float pct = 0f;
                foreach (var m in modifiers) pct += m.ResourceGainPercent;
                return Math.Max(0f, 1f + pct / 100f);
            }
        }

        public int CombatLevelBonus => CombatLevelBonusFor(1);

        public int DefenseLevelBonus => DefenseLevelBonusFor(1);

        public int ItemCombatLevelBonus => ItemCombatLevelBonusFor(1);

        public int ItemDefenseLevelBonus => ItemDefenseLevelBonusFor(1);

        public int CombatLevelBonusFor(int baseLevel, Modifier exclude = null) =>
            ComputeLevelBonus(baseLevel, isDefense: false, isItem: false, exclude);

        public int DefenseLevelBonusFor(int baseLevel) =>
            ComputeLevelBonus(baseLevel, isDefense: true, isItem: false);

        public int ItemCombatLevelBonusFor(int baseLevel) =>
            ComputeLevelBonus(baseLevel, isDefense: false, isItem: true);

        public int ItemDefenseLevelBonusFor(int baseLevel) =>
            ComputeLevelBonus(baseLevel, isDefense: true, isItem: true);

        int ComputeLevelBonus(int baseLevel, bool isDefense, bool isItem, Modifier exclude = null)
        {
            int uncapped = 0;
            for (int i = 0; i < modifiers.Count; i++)
            {
                var m = modifiers[i];
                if (m == exclude || (isItem && !m.CombatLevelAppliesToItems)) continue;
                int b = isDefense ? m.DefenseLevelBonus : m.CombatLevelBonus;
                if (b == 0) continue;
                int cap = isDefense ? m.DefenseLevelBonusCap : m.CombatLevelBonusCap;
                if (b < 0 || cap >= 5) uncapped += b;
            }
            int current = baseLevel + uncapped;
            for (int i = 0; i < modifiers.Count; i++)
            {
                var m = modifiers[i];
                if (m == exclude || (isItem && !m.CombatLevelAppliesToItems)) continue;
                int b = isDefense ? m.DefenseLevelBonus : m.CombatLevelBonus;
                if (b <= 0) continue;
                int cap = isDefense ? m.DefenseLevelBonusCap : m.CombatLevelBonusCap;
                if (cap >= 5) continue;
                if (current < cap) current = Math.Min(cap, current + b);
            }
            return current - baseLevel;
        }

        public bool AllowsZeroLevelReduction
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].CanLowerLevelToZero) return true;
                return false;
            }
        }

        /// <summary>Hard upper cap on combat/defense LVL >= 1 (inherits from a corrupted decoy owner so its Stands/summons stay capped too).</summary>
        public int HardCombatLevelCap
        {
            get
            {
                int cap = 6;
                var cur = this;
                int guard = 0;
                while (cur != null && guard++ < 4)
                {
                    for (int i = 0; i < cur.modifiers.Count; i++)
                    {
                        int mc = cur.modifiers[i].HardCombatLevelCap;
                        if (mc < cap) cap = mc;
                    }
                    if (cur.Kind != UnitKind.Decoy && cur.Kind != UnitKind.Summon) break;
                    var parent = ownerSim?.GetUnit(cur.OwnerUnitId);
                    if (parent == null || parent.Kind == UnitKind.Hero || parent.Kind == UnitKind.Master) break;
                    cur = parent;
                }
                return cap;
            }
        }

        /// <summary>True when a modifier forbids combo (G) abilities on this unit.</summary>
        public bool BlocksComboAbilities
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].BlocksComboAbilities) return true;
                return false;
            }
        }

        /// <summary>True when a modifier forbids using item <paramref name="id"/> on this unit.</summary>
        public bool BlocksItemUse(ItemId id)
        {
            for (int i = 0; i < modifiers.Count; i++)
                if (modifiers[i].BlocksItemUse(id)) return true;
            return false;
        }

        /// <summary>Hero unit id currently possessing and controlling this unit, or -1 if none.</summary>
        public int PossessedByHeroId
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    int id = modifiers[i].PossessorHeroId;
                    if (id >= 0) return id;
                }
                return -1;
            }
        }

        /// <summary>
        /// Effective combat-team override when this unit (or its owning hero, for summons/stands) is possessed,
        /// or -1 when using normal <see cref="Team"/> hostility. Governs both outgoing and incoming combat targeting
        /// while preserving <see cref="Team"/> for round scoring and overhead HP bar colors.
        /// </summary>
        public int PossessedAttackTeam
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    int team = modifiers[i].OutgoingHostileTeam;
                    if (team >= 0) return team;
                }
                if ((Kind == UnitKind.Summon || Kind == UnitKind.Decoy) && ownerSim != null && OwnerUnitId >= 0)
                {
                    var owner = ownerSim.GetUnit(OwnerUnitId);
                    if (owner != null && owner != this)
                        return owner.PossessedAttackTeam;
                }
                return -1;
            }
        }

        /// <summary>Effective combat team used for outgoing and incoming attacks, skills, dashes, and projectiles.</summary>
        public int EffectiveAttackTeam
        {
            get
            {
                int possessedTeam = PossessedAttackTeam;
                return possessedTeam >= 0 ? possessedTeam : Team;
            }
        }

        /// <summary>True when this unit's local player should view a forked delusion illusion simulation.</summary>
        public bool TryGetLocalDelusionIllusion(out int possessorHeroId, out byte sessionId) =>
            TryGetLocalDelusionIllusion(out possessorHeroId, out sessionId, out _, out _);

        /// <summary>
        /// True when this unit's local player should view a forked delusion illusion simulation, also reporting
        /// remaining seconds before shatter and the collapse lead window.
        /// </summary>
        public bool TryGetLocalDelusionIllusion(
            out int possessorHeroId,
            out byte sessionId,
            out float decayRemaining,
            out float decayLeadTime)
        {
            for (int i = 0; i < modifiers.Count; i++)
            {
                var m = modifiers[i];
                if (m.GrantsLocalDelusionIllusion && m.Remaining > 0f)
                {
                    possessorHeroId = m.PossessorHeroId;
                    sessionId = m.DelusionSessionId;
                    decayRemaining = m.DelusionDecayRemaining;
                    decayLeadTime = m.DelusionDecayLeadTime;
                    return true;
                }
            }
            possessorHeroId = -1;
            sessionId = 0;
            decayRemaining = float.PositiveInfinity;
            decayLeadTime = 0f;
            return false;
        }

        /// <summary>True when this unit is a controllable corrupted hero copy (or a Stand/summon owned by one).</summary>
        public bool IsCorruptedHero
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].IsCorruptedHero) return true;
                return false;
            }
        }

        /// <summary>Hero unit id explicitly assigned to control this companion unit, or -1 if none.</summary>
        public int CompanionControllerHeroId
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    int id = modifiers[i].CompanionControllerHeroId;
                    if (id >= 0) return id;
                }
                return -1;
            }
        }

        /// <summary>True when dead allied heroes on the same team may also issue companion orders to this unit.</summary>
        internal bool AllowsDeadAllyCompanionControl
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].AllowsDeadAllyCompanionControl) return true;
                return false;
            }
        }

        /// <summary>True when this unit is a corrupted hero copy OR a Stand/companion owned directly by a corrupted hero copy (for shared visual &amp; LVL styling).</summary>
        public bool IsCorruptedOrOwnedByCorrupted
        {
            get
            {
                if (IsCorruptedHero) return true;
                if (Kind != UnitKind.Decoy && Kind != UnitKind.Summon) return false;
                var cur = ownerSim?.GetUnit(OwnerUnitId);
                int guard = 0;
                while (cur != null && guard++ < 4 && (cur.Kind == UnitKind.Decoy || cur.Kind == UnitKind.Summon))
                {
                    if (cur.IsCorruptedHero) return true;
                    cur = ownerSim?.GetUnit(cur.OwnerUnitId);
                }
                return false;
            }
        }

        /// <summary>True for real heroes and controllable corrupted hero copies (eligible for basic attacks and hero combat orders).</summary>
        public bool IsHeroCombatant => Kind == UnitKind.Hero || IsCorruptedHero;

        /// <summary>Aggregates the strongest active chromatic color-sever visual state from this unit's modifiers (0..10 cuts).</summary>
        public bool TryGetChromaticDrain(out int cutCount, out int hueMask, out float severFlash)
        {
            return TryGetScreenChromaticDrain(out cutCount, out hueMask, out severFlash, out _);
        }

        /// <summary>Aggregates the strongest active chromatic color-sever state together with full-screen camera weight [0..1].</summary>
        public bool TryGetScreenChromaticDrain(out int cutCount, out int hueMask, out float severFlash, out float screenWeight)
        {
            int bestCuts = 0;
            int combinedMask = 0;
            float bestFlash = 0f;
            float bestWeight = 0f;
            bool any = false;
            for (int i = 0; i < modifiers.Count; i++)
            {
                var m = modifiers[i];
                if (!m.TryGetChromaticDrain(out int c, out int mask, out float fl)) continue;
                any = true;
                if (c > bestCuts) bestCuts = c;
                combinedMask |= mask;
                if (fl > bestFlash) bestFlash = fl;
                float w = Math.Clamp(m.ChromaticScreenWeight, 0f, 1f);
                if (w > bestWeight) bestWeight = w;
            }
            cutCount = bestCuts;
            hueMask = combinedMask;
            severFlash = bestFlash;
            screenWeight = bestWeight;
            return any;
        }

        internal int VisualSnapCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < abilities.Count; i++) total += abilities[i].VisualSnapCount;
                return total;
            }
        }

        public bool HasModifierActionBlocker
        {
            get
            {
                for (int i = 0; i < modifiers.Count; i++)
                    if (modifiers[i].BlocksActions) return true;
                return false;
            }
        }

        public bool HasActionBlocker
        {
            get
            {
                if (HasModifierActionBlocker) return true;
                if (!hasBlocksActionsAbility) return false;
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].BlocksActions(this)) return true;
                return false;
            }
        }

        public bool HasOrderBlockingAbility
        {
            get
            {
                for (int i = 0; i < abilities.Count; i++)
                    if (abilities[i].BlocksOrder(this, default)) return true;
                return false;
            }
        }

        const uint CapProjectileSpeed   = 1u << 0;
        const uint CapVisionIsolation   = 1u << 1;
        const uint CapPropClutter       = 1u << 2;
        const uint CapStepAlways        = 1u << 3;
        const uint CapStepWhileDead     = 1u << 4;
        const uint CapStepAbility       = 1u << 5;
        const uint CapStepPostTurn      = 1u << 6;
        const uint CapFollowAfterDashes = 1u << 7;
        const uint CapUnitHeight        = 1u << 8;
        const uint CapFirstPerson       = 1u << 9;
        const uint CapFreePathing       = 1u << 10;
        const uint CapCamo              = 1u << 11;
        const uint CapHiddenFromMap     = 1u << 12;
        const uint CapMoveSpeed         = 1u << 13;
        const uint CapSlowImmunity      = 1u << 14;
        const uint CapKnockbackBlocker  = 1u << 15;
        const uint CapTeamVisionSpots   = 1u << 16;
        const uint CapTrueSight         = 1u << 17;
        const uint CapTargetReveal      = 1u << 18;
        const uint CapVisionModifier    = 1u << 19;
        const uint CapDynamicTerrain    = 1u << 20;
        const uint CapComboProtected    = 1u << 21;
        const uint CapComboAnchored     = 1u << 22;
        const uint CapTicksCdWhileDead  = 1u << 23;
        const uint CapPassiveStats      = 1u << 24;
        const uint CapPersistentInvis   = 1u << 25;
        const uint CapHidesHealth       = 1u << 26;
        const uint CapDirectOnly        = 1u << 27;
        const uint CapBlocksActions     = 1u << 28;
        const uint CapIgnoresStunActive = 1u << 29;
        const uint CapSharesOwnerHealth = 1u << 30;
        const uint CapIgnoresTrueSight  = 1u << 31;

        internal const byte ModCapStepPostCooldown = 1 << 0;
        internal const byte ModCapCooldownTickRate = 1 << 1;

        static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, uint> AbilityOverrideCaps =
            new System.Collections.Concurrent.ConcurrentDictionary<Type, uint>();

        static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, byte> ModifierOverrideCaps =
            new System.Collections.Concurrent.ConcurrentDictionary<Type, byte>();

        static uint GetAbilityOverrideCaps(Type type) => AbilityOverrideCaps.GetOrAdd(type, ComputeAbilityOverrideCaps);

        internal static byte GetModifierOverrideCaps(Type type) => ModifierOverrideCaps.GetOrAdd(type, ComputeModifierOverrideCaps);

        static bool MatchesMethodOrIface(string fullName, string simpleName) =>
            fullName == simpleName
            || (fullName.Length > simpleName.Length
                && fullName[fullName.Length - simpleName.Length - 1] == '.'
                && fullName.EndsWith(simpleName, StringComparison.Ordinal));

        static uint ComputeAbilityOverrideCaps(Type type)
        {
            const System.Reflection.BindingFlags DeclaredFlags =
                System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            uint mask = 0u;
            bool isPassiveStats = typeof(IPassiveStatsAbility).IsAssignableFrom(type);
            if (isPassiveStats) mask |= CapPassiveStats;
            if (typeof(IFirstPersonModeAbility).IsAssignableFrom(type)) mask |= CapFirstPerson;
            if (typeof(INonComboKnockbackGuardAbility).IsAssignableFrom(type)) mask |= CapKnockbackBlocker;
            if (typeof(ITeamVisionSpotsAbility).IsAssignableFrom(type)) mask |= CapTeamVisionSpots;
            if (typeof(IDynamicTerrainAbility).IsAssignableFrom(type)) mask |= CapDynamicTerrain;

            var baseType = typeof(Ability);
            for (var t = type; t != null && t != baseType; t = t.BaseType)
            {
                var methods = t.GetMethods(DeclaredFlags);
                for (int i = 0; i < methods.Length; i++)
                {
                    string name = methods[i].Name;
                    if (name == nameof(Ability.ModifyProjectileSpeedScale)) mask |= CapProjectileSpeed;
                    else if (name == nameof(Ability.IsolatesEnemyVisionActive)) mask |= CapVisionIsolation;
                    else if (name == nameof(Ability.EnablesProceduralMapClutter) || name == nameof(Ability.InteractivePropReach)) mask |= CapPropClutter;
                    else if (name == nameof(Ability.StepAlways)) mask |= CapStepAlways;
                    else if (name == nameof(Ability.StepWhileDead)) mask |= CapStepWhileDead;
                    else if (name == nameof(Ability.StepAbility)) mask |= CapStepAbility;
                    else if (name == nameof(Ability.StepPostTurn)) mask |= CapStepPostTurn;
                    else if (name == nameof(Ability.FollowAfterDashes)) mask |= CapFollowAfterDashes;
                    else if (name == nameof(Ability.UnitHeight)) mask |= CapUnitHeight;
                    else if (name == nameof(Ability.GrantsFreePathingActive)) mask |= CapFreePathing;
                    else if (name == nameof(Ability.IsHiddenFromMapActive)) mask |= CapHiddenFromMap;
                    else if (name == nameof(Ability.IgnoresMoveSpeedSlowsActive)) mask |= CapSlowImmunity | CapMoveSpeed;
                    else if (name == nameof(Ability.BlocksTargetKnockback)) mask |= CapKnockbackBlocker;
                    else if (name == nameof(Ability.GrantsTrueSightInVision)) mask |= CapTrueSight;
                    else if (name == nameof(Ability.RevealsTargetWithTrueSight)) mask |= CapTargetReveal;
                    else if (name == nameof(Ability.TryModifyVision)) mask |= CapVisionModifier;
                    else if (name == nameof(Ability.IsComboProtectedActive)) mask |= CapComboProtected;
                    else if (name == nameof(Ability.IsComboAnchoredActive)) mask |= CapComboAnchored;
                    else if (name == "get_" + nameof(Ability.TicksCooldownWhileDead)) mask |= CapTicksCdWhileDead;
                    else if (name == nameof(Ability.IsDirectOnlyActive)) mask |= CapDirectOnly;
                    else if (name == nameof(Ability.BlocksActions)) mask |= CapBlocksActions;
                    else if (name == nameof(Ability.IgnoresStunDuringActive)) mask |= CapIgnoresStunActive;
                    else if (name == "get_" + nameof(Ability.SharesOwnerHealth)) mask |= CapSharesOwnerHealth;
                    else if (isPassiveStats)
                    {
                        if (MatchesMethodOrIface(name, nameof(IPassiveStatsAbility.GrantsCamouflage))) mask |= CapCamo;
                        else if (MatchesMethodOrIface(name, nameof(IPassiveStatsAbility.MoveSpeedBonus))
                            || MatchesMethodOrIface(name, nameof(IPassiveStatsAbility.MoveSpeedCap))) mask |= CapMoveSpeed;
                        else if (MatchesMethodOrIface(name, nameof(IPassiveStatsAbility.VisionRadiusBonus))) mask |= CapVisionModifier;
                        else if (MatchesMethodOrIface(name, nameof(IPassiveStatsAbility.GrantsPersistentInvisibility))) mask |= CapPersistentInvis;
                        else if (MatchesMethodOrIface(name, nameof(IPassiveStatsAbility.IgnoresTrueSight))) mask |= CapIgnoresTrueSight;
                        else if (MatchesMethodOrIface(name, nameof(IPassiveStatsAbility.HidesHealthFromEnemies))) mask |= CapHidesHealth;
                    }
                }
            }
            return mask;
        }

        static byte ComputeModifierOverrideCaps(Type type)
        {
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            byte mask = 0;
            var baseType = typeof(Modifier);
            var methods = type.GetMethods(Flags);
            for (int i = 0; i < methods.Length; i++)
            {
                var m = methods[i];
                if (m.DeclaringType == baseType) continue;
                string name = m.Name;
                if (name == nameof(Modifier.StepPostCooldown)) mask |= ModCapStepPostCooldown;
                else if (name == "get_" + nameof(Modifier.CooldownTickRateMultiplier)) mask |= ModCapCooldownTickRate;
            }
            return mask;
        }

        internal DashState ObtainDashForLaunch(Vector2 destination, float speed, int abilityIndex, DashParams p)
        {
            useAltDash = !useAltDash;
            ref var slot = ref (useAltDash ? ref cachedDashAlt : ref cachedDash);
            if (ReferenceEquals(slot, Dash) || ReferenceEquals(slot, finishingDash))
                slot = ref (useAltDash ? ref cachedDash : ref cachedDashAlt);
            if (slot == null)
                slot = new DashState(destination, speed, abilityIndex, p);
            else
                slot.ResetForLaunch(destination, speed, abilityIndex, p);
            return slot;
        }

        internal DashState ObtainDashForSnapshot(Vector2 destination, float speed, int abilityIndex, DashParams p, float elapsed, int hitSegment)
        {
            var target = Dash ?? cachedDash;
            if (target == null)
            {
                target = new DashState(destination, speed, abilityIndex, p) { Elapsed = elapsed, HitSegmentIndex = hitSegment };
                cachedDash = target;
            }
            else
            {
                target.ResetFromSnapshot(destination, speed, abilityIndex, p, elapsed, hitSegment);
            }
            return target;
        }

        internal KnockbackState ObtainKnockback(Vector2 start, Vector2 end, float duration, int clockOwnerId, float elapsed = 0f, float height = 0f,
            int sourceAbilityIndex = -1, bool passThroughTerrain = false, byte startZone = 0, ushort startComponent = 0,
            bool sweepEnemies = false, bool suppressImpactCallback = false, float startHeight = 0f)
        {
            if (cachedKnockback == null)
                cachedKnockback = new KnockbackState(start, end, duration, clockOwnerId, elapsed, height, sourceAbilityIndex, passThroughTerrain, startZone, startComponent, sweepEnemies, suppressImpactCallback, startHeight);
            else
                cachedKnockback.Reset(start, end, duration, clockOwnerId, elapsed, height, sourceAbilityIndex, passThroughTerrain, startZone, startComponent, sweepEnemies, suppressImpactCallback, startHeight);
            return cachedKnockback;
        }

        internal KnockbackState ObtainKnockbackForSnapshot(Vector2 start, Vector2 end, float duration, int clockOwnerId, float elapsed, float height,
            int sourceAbilityIndex, bool passThroughTerrain, byte startZone, ushort startComponent, bool sweepEnemies, bool suppressImpactCallback, float startHeight = 0f) =>
            ObtainKnockback(start, end, duration, clockOwnerId, elapsed, height, sourceAbilityIndex, passThroughTerrain, startZone, startComponent, sweepEnemies, suppressImpactCallback, startHeight);

        internal Modifier RentPooledModifier(int modTypeId) => ownerSim?.RentPooledModifier(modTypeId);

        internal void ReturnPooledModifier(Modifier m) => ownerSim?.ReturnPooledModifier(m);

        internal void SnapPosition(Vector2 position, long teleportTick = -1)
        {
            Position = position;
            for (int i = 0; i < history.Length; i++) history[i] = position;
            if (teleportTick >= 0) LastTeleportTick = teleportTick;
        }

        internal void ClearAbilities()
        {
            abilities.Clear();
            hasHeightAbility = false;
            hasCrossUnitHeightAbility = false;
            hasProjectileSpeedModifier = false;
            hasSpatialBarrier = false;
            hasMapPropImpactListener = false;
            hasDynamicTerrain = false;
            hasVisionIsolation = false;
            hasPropClutterAbility = false;
            hasAttackClockCaptor = false;
            hasFirstPersonAbility = false;
            hasFreePathingAbility = false;
            hasCamoAbility = false;
            hasHiddenFromMapAbility = false;
            hasMoveSpeedAbility = false;
            hasSlowImmunityAbility = false;
            hasKnockbackBlocker = false;
            hasTeamVisionSpots = false;
            hasTrueSightAbility = false;
            hasTargetRevealAbility = false;
            hasVisionModifierAbility = false;
            hasComboProtectedAbility = false;
            hasComboAnchoredAbility = false;
            hasPassiveStatsAbility = false;
            hasPersistentInvisAbility = false;
            hasIgnoresTrueSightAbility = false;
            hasHidesHealthAbility = false;
            hasDirectOnlyAbility = false;
            hasBlocksActionsAbility = false;
            hasIgnoresStunActiveAbility = false;
            hasSharesOwnerHealthAbility = false;
            hasOverflowAbilities = false;
            stepAlwaysMask = 0u;
            stepWhileDeadMask = 0u;
            stepAbilityMask = 0u;
            stepPostTurnMask = 0u;
            followAfterDashesMask = 0u;
            selfHeightAbilityMask = 0u;
            ticksCooldownWhileDeadMask = 0u;
            knockbackBlockerMask = 0u;
            ClearPendingCast();
            if (ownerSim != null) ownerSim.abilityTopologyVersion++;
        }

        public T AddAbility<T>(T ability) where T : Ability
        {
            int idx = abilities.Count;
            abilities.Add(ability);
            uint bit = idx < 32 ? (1u << idx) : 0u;
            if (idx >= 32) hasOverflowAbilities = true;
            if (ability is ISpatialBarrierAbility) hasSpatialBarrier = true;
            if (ability is IMapPropImpactListener) hasMapPropImpactListener = true;
            if (ability is IAttackClockCaptor) hasAttackClockCaptor = true;
            uint caps = GetAbilityOverrideCaps(ability.GetType());
            if ((caps & CapProjectileSpeed) != 0) hasProjectileSpeedModifier = true;
            if ((caps & CapVisionIsolation) != 0) hasVisionIsolation = true;
            if ((caps & CapPropClutter) != 0) hasPropClutterAbility = true;
            if ((caps & CapStepAlways) != 0) stepAlwaysMask |= bit;
            if ((caps & CapStepWhileDead) != 0) stepWhileDeadMask |= bit;
            if ((caps & CapStepAbility) != 0) stepAbilityMask |= bit;
            if ((caps & CapStepPostTurn) != 0) stepPostTurnMask |= bit;
            if ((caps & CapFollowAfterDashes) != 0) followAfterDashesMask |= bit;
            if ((caps & CapUnitHeight) != 0 || ability.AffectsUnitHeight || ability.CanElevateOtherUnits)
            {
                hasHeightAbility = true;
                selfHeightAbilityMask |= bit;
            }
            if (ability.CanElevateOtherUnits) hasCrossUnitHeightAbility = true;
            if ((caps & CapFirstPerson) != 0) hasFirstPersonAbility = true;
            if ((caps & CapFreePathing) != 0) hasFreePathingAbility = true;
            if ((caps & CapCamo) != 0) hasCamoAbility = true;
            if ((caps & CapHiddenFromMap) != 0) hasHiddenFromMapAbility = true;
            if ((caps & CapMoveSpeed) != 0) hasMoveSpeedAbility = true;
            if ((caps & CapSlowImmunity) != 0) hasSlowImmunityAbility = true;
            if ((caps & CapKnockbackBlocker) != 0)
            {
                hasKnockbackBlocker = true;
                knockbackBlockerMask |= bit;
            }
            if ((caps & CapTeamVisionSpots) != 0) hasTeamVisionSpots = true;
            if ((caps & CapTrueSight) != 0) hasTrueSightAbility = true;
            if ((caps & CapTargetReveal) != 0) hasTargetRevealAbility = true;
            if ((caps & CapVisionModifier) != 0) hasVisionModifierAbility = true;
            if ((caps & CapDynamicTerrain) != 0) hasDynamicTerrain = true;
            if ((caps & CapComboProtected) != 0) hasComboProtectedAbility = true;
            if ((caps & CapComboAnchored) != 0) hasComboAnchoredAbility = true;
            if ((caps & CapTicksCdWhileDead) != 0 || ability.TicksCooldownWhileDead) ticksCooldownWhileDeadMask |= bit;
            if ((caps & CapPassiveStats) != 0) hasPassiveStatsAbility = true;
            if ((caps & CapPersistentInvis) != 0) hasPersistentInvisAbility = true;
            if ((caps & CapIgnoresTrueSight) != 0) hasIgnoresTrueSightAbility = true;
            if ((caps & CapHidesHealth) != 0) hasHidesHealthAbility = true;
            if ((caps & CapDirectOnly) != 0) hasDirectOnlyAbility = true;
            if ((caps & CapBlocksActions) != 0) hasBlocksActionsAbility = true;
            if ((caps & CapIgnoresStunActive) != 0) hasIgnoresStunActiveAbility = true;
            if ((caps & CapSharesOwnerHealth) != 0 || ability.SharesOwnerHealth) hasSharesOwnerHealthAbility = true;
            if (ownerSim != null) ownerSim.abilityTopologyVersion++;
            return ability;
        }

        public bool HasAbility(Ability ability) => abilities.Contains(ability);

        /// <summary>Maintains <see cref="Modifier.IsAttached"/> and per-unit modifier hook counters across all mutations.</summary>
        internal sealed class ModifierList : IReadOnlyList<Modifier>
        {
            readonly Unit owner;
            readonly List<Modifier> items = new List<Modifier>();

            internal ModifierList(Unit owner) => this.owner = owner;

            public int Count => items.Count;

            public Modifier this[int index]
            {
                get => items[index];
                internal set
                {
                    var old = items[index];
                    if (ReferenceEquals(old, value)) return;
                    bool cdChanged = false;
                    if (old != null)
                    {
                        byte oldCaps = GetModifierOverrideCaps(old.GetType());
                        if ((oldCaps & ModCapStepPostCooldown) != 0) owner.postCooldownModifierCount--;
                        if ((oldCaps & ModCapCooldownTickRate) != 0) { owner.cooldownTickRateModCount--; cdChanged = true; }
                    }
                    items[index] = value;
                    if (value != null)
                    {
                        value.IsAttached = true;
                        byte newCaps = GetModifierOverrideCaps(value.GetType());
                        if ((newCaps & ModCapStepPostCooldown) != 0) owner.postCooldownModifierCount++;
                        if ((newCaps & ModCapCooldownTickRate) != 0) { owner.cooldownTickRateModCount++; cdChanged = true; }
                    }
                    if (cdChanged) owner.RefreshCooldownTimeScale();
                }
            }

            internal void Add(Modifier m)
            {
                items.Add(m);
                m.IsAttached = true;
                byte caps = GetModifierOverrideCaps(m.GetType());
                if ((caps & ModCapStepPostCooldown) != 0) owner.postCooldownModifierCount++;
                if ((caps & ModCapCooldownTickRate) != 0)
                {
                    owner.cooldownTickRateModCount++;
                    owner.RefreshCooldownTimeScale();
                }
            }

            internal bool Remove(Modifier m)
            {
                if (m == null || !items.Remove(m)) return false;
                bool cdChanged = false;
                OnRemoved(m, ref cdChanged);
                if (cdChanged) owner.RefreshCooldownTimeScale();
                return true;
            }

            internal void RemoveAt(int index)
            {
                var m = items[index];
                items.RemoveAt(index);
                bool cdChanged = false;
                OnRemoved(m, ref cdChanged);
                if (cdChanged) owner.RefreshCooldownTimeScale();
            }

            internal void RemoveRange(int index, int count)
            {
                bool cdChanged = false;
                int end = index + count;
                for (int i = index; i < end; i++)
                    OnRemoved(items[i], ref cdChanged);
                items.RemoveRange(index, count);
                if (cdChanged) owner.RefreshCooldownTimeScale();
            }

            internal int RemoveAll(Predicate<Modifier> match)
            {
                int freeIndex = 0;
                int count = items.Count;
                while (freeIndex < count && !match(items[freeIndex])) freeIndex++;
                if (freeIndex >= count) return 0;

                bool cdChanged = false;
                OnRemoved(items[freeIndex], ref cdChanged);
                int current = freeIndex + 1;
                while (current < count)
                {
                    var item = items[current++];
                    if (match(item))
                        OnRemoved(item, ref cdChanged);
                    else
                        items[freeIndex++] = item;
                }
                int removed = count - freeIndex;
                items.RemoveRange(freeIndex, removed);
                if (cdChanged) owner.RefreshCooldownTimeScale();
                return removed;
            }

            internal void Clear()
            {
                int count = items.Count;
                if (count == 0) return;
                bool hadCd = owner.cooldownTickRateModCount > 0;
                for (int i = 0; i < count; i++)
                    items[i].IsAttached = false;
                items.Clear();
                owner.postCooldownModifierCount = 0;
                owner.cooldownTickRateModCount = 0;
                if (hadCd) owner.RefreshCooldownTimeScale();
            }

            internal bool Contains(Modifier m) => items.Contains(m);
            internal int IndexOf(Modifier m) => items.IndexOf(m);
            internal bool Exists(Predicate<Modifier> match) => items.Exists(match);

            internal void CopyTo(List<Modifier> dest)
            {
                int count = items.Count;
                for (int i = 0; i < count; i++)
                    dest.Add(items[i]);
            }

            void OnRemoved(Modifier m, ref bool cdChanged)
            {
                m.IsAttached = false;
                byte caps = GetModifierOverrideCaps(m.GetType());
                if ((caps & ModCapStepPostCooldown) != 0) owner.postCooldownModifierCount--;
                if ((caps & ModCapCooldownTickRate) != 0) { owner.cooldownTickRateModCount--; cdChanged = true; }
            }

            public List<Modifier>.Enumerator GetEnumerator() => items.GetEnumerator();
            IEnumerator<Modifier> IEnumerable<Modifier>.GetEnumerator() => items.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => items.GetEnumerator();
        }

        /// <summary>Maintains <see cref="activeItemCooldownMask"/> automatically whenever an item cooldown changes.</summary>
        internal sealed class ItemCooldownArray
        {
            readonly Unit owner;
            readonly float[] values;

            internal ItemCooldownArray(Unit owner, int length)
            {
                this.owner = owner;
                values = new float[length];
            }

            internal int Length => values.Length;

            internal float this[int index]
            {
                get => values[index];
                set
                {
                    values[index] = value;
                    if ((uint)index < 64u)
                    {
                        ulong bit = 1UL << index;
                        if (value > 0f) owner.activeItemCooldownMask |= bit;
                        else owner.activeItemCooldownMask &= ~bit;
                    }
                }
            }

            internal void Clear()
            {
                Array.Clear(values, 0, values.Length);
                owner.activeItemCooldownMask = 0UL;
            }

            internal void RebuildMask()
            {
                ulong mask = 0UL;
                int limit = Math.Min(values.Length, 64);
                for (int i = 1; i < limit; i++)
                    if (values[i] > 0f) mask |= 1UL << i;
                owner.activeItemCooldownMask = mask;
            }
        }
    }
}
