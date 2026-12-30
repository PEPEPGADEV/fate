using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Fbt.Core.Tests")]
[assembly: InternalsVisibleTo("Fbt.View.Tests")]

namespace Fbt.Core
{
    // The world. Everything advances only in Step(), in unit spawn order.
    public sealed partial class Simulation
    {
        // 60 Hz: hero duels need fine timing (parry/combo windows, dash contact); see DECISIONS.md.
        // Durations are in seconds everywhere, so nothing else depends on this number.
        public const int TickRate = 60;
        public const float TickDt = 1f / TickRate;
        /// <summary>How long gameplay events remain in snapshots (0.5 s: survives 15 lost 30 Hz snapshots).</summary>
        public const int EventRetentionTicks = TickRate / 2;
        public const int MaxEvents = 64;
        // Absorbs float drift when a duration is counted down tick by tick (far below one tick).
        internal const float Epsilon = 1e-4f;

        readonly List<Unit> units = new List<Unit>();
        readonly List<SimEvent> events = new List<SimEvent>();
        readonly List<Modifier> stepModifiers = new List<Modifier>();
        readonly List<(Unit owner, IDynamicTerrainAbility ability)> dynamicTerrainSources = new List<(Unit, IDynamicTerrainAbility)>(4);
        readonly List<(Unit owner, Ability ability)> crossUnitHeightSources = new List<(Unit, Ability)>(8);
        List<Modifier>[] modifierPools;
        const int MaxPooledModifiersPerType = 12;
        readonly NavPathfinder pathfinder = new NavPathfinder();
        MapNavGrid baseNav;
        MapNavGrid dynamicNav;
        bool dynamicNavActive;
        uint nextEventId = 1;
        internal int abilityTopologyVersion;
        int cachedTopologyVersion = -1;
        bool anyUnitHasHeightAbility;
        bool anyProjectileSpeedModifier;
        bool anySpatialBarrier;
        bool anyMapPropImpactListener;
        bool anyDynamicTerrain;
        bool anyVisionIsolation;
        bool anyInteractivePropBatter;
        bool anyKnockbackBlocker;

        static readonly byte[] DeBruijn32 =
        {
            0, 1, 28, 2, 29, 14, 24, 3, 30, 22, 20, 15, 25, 17, 4, 8,
            31, 27, 13, 23, 21, 19, 16, 7, 26, 12, 18, 6, 11, 5, 10, 9
        };

        static int TrailingZeroCount32(uint v) =>
            DeBruijn32[((uint)((int)v & -(int)v) * 0x077CB531u) >> 27];

        internal Modifier RentPooledModifier(int modTypeId)
        {
            if (modifierPools == null || (uint)modTypeId >= (uint)modifierPools.Length) return null;
            var bucket = modifierPools[modTypeId];
            if (bucket == null || bucket.Count == 0) return null;
            int last = bucket.Count - 1;
            var m = bucket[last];
            bucket.RemoveAt(last);
            return m;
        }

        internal void ReturnPooledModifier(Modifier m)
        {
            if (m == null) return;
            m.Parent = null;
            m.Caster = null;
            m.Remaining = 0f;
            m.IsAttached = false;
            int id = ModifierTypes.IdOf(m);
            if (id < 0) return;
            if (modifierPools == null)
                modifierPools = new List<Modifier>[Math.Max(256, id + 16)];
            else if (id >= modifierPools.Length)
                Array.Resize(ref modifierPools, Math.Max(modifierPools.Length * 2, id + 16));
            var bucket = modifierPools[id] ??= new List<Modifier>(4);
            if (bucket.Count < MaxPooledModifiersPerType)
                bucket.Add(m);
        }

        public IReadOnlyList<SimEvent> Events => events;
        public MapNavGrid Nav
        {
            get => dynamicNavActive ? dynamicNav : baseNav;
            set
            {
                var unwrapped = value?.BaseGrid;
                if (ReferenceEquals(baseNav, unwrapped)) return;
                baseNav = unwrapped;
                dynamicNav = null;
                dynamicNavActive = false;
                ResetAppliedStaticPropNavMask();
                SyncDynamicPropNav();
            }
        }
        public bool Paused { get; set; }
        public sbyte PauseTeam { get; set; } = -1;
        /// <summary>Optional bitmask of connected human hero IDs (0..63) set by the network layer so bots never block Event Briefing pauses.</summary>
        public ulong RequiredHumanHeroMask { get; set; }
        /// <summary>True while an event start briefing is waiting for every required player to confirm reading it.</summary>
        public bool IsEventBriefingPaused => Rounds.Enabled && Rounds.EventBriefing.IsActive;
        /// <summary>True while the Round 10 Tohno Mansion finale cinema movie is playing before transitioning to the next round.</summary>
        public bool IsMansionFinaleActive => Rounds.Enabled && Rounds.TohnoMansionEvent.Active && Rounds.TohnoMansionEvent.FinaleActive;
        /// <summary>True while the Stage 5 Angra Mainyu awakening intro cutscene is playing in Fuyuki center.</summary>
        public bool IsAngraIntroActive => Rounds.AngraMainyu.Active && Rounds.AngraMainyu.BossAlive && Rounds.AngraMainyu.IntroRemaining > 0f
            && (!Rounds.Enabled || (Rounds.Active && !Rounds.InBuyPhase && !IsEventBriefingPaused));
        /// <summary>True while Free-For-All hostility is active (Round 10 Tohno Mansion Event: every hero is hostile to every other hero).</summary>
        public bool IsFreeForAll => Rounds.TohnoMansionEvent.Active;
        /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are enemies (respecting Free-For-All and shared hero/stand/summon ownership).</summary>
        public bool AreHostile(Unit a, Unit b) => a.IsHostile(b);
        /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are allies (self/own summons always allied; no teammates during Free-For-All).</summary>
        public bool AreAllies(Unit a, Unit b) => a.IsAlly(b);
        /// <summary>True while combat is frozen by an event cinematic hold (post-Duel Void escape, Mansion finale, or Angra Mainyu intro cutscene).</summary>
        public bool IsCombatFrozenByRoundEvent => Rounds.Duel.IsVoidEscapeHold || IsMansionFinaleActive || IsAngraIntroActive;
        /// <summary>True when either manual/disconnect pause or an event briefing pause holds the simulation.</summary>
        public bool IsSimulationPaused => Paused || IsEventBriefingPaused;
        public TrainingDummyState Dummy { get; } = new TrainingDummyState();

        internal void EmitEvent(int unitId, SimEventKind kind, int abilityIndex = -1, DashEnd dashEnd = default, Vector2 position = default, int secondaryId = -1)
        {
            if (events.Count >= MaxEvents) events.RemoveAt(0);
            events.Add(new SimEvent(nextEventId++, Tick, unitId, kind, abilityIndex, dashEnd, position, secondaryId));
        }

        internal void RecordCastStart(Unit unit, int abilityIndex)
        {
            unit.LastCastAbility = abilityIndex;
            unit.LastCastTick = Tick;
            unit.CastSeq++;
            if (abilityIndex >= 0 && abilityIndex < unit.abilities.Count) NoteCast(unit.abilities[abilityIndex], null);
            EmitEvent(unit.Id, SimEventKind.CastStart, abilityIndex, secondaryId: unit.CastSeq);
        }

        internal void RecordCastExecute(Unit unit, int abilityIndex)
        {
            unit.LastExecuteAbility = abilityIndex;
            unit.LastExecuteTick = Tick;
            unit.ExecuteSeq++;
            EmitEvent(unit.Id, SimEventKind.CastExecute, abilityIndex, secondaryId: unit.ExecuteSeq);
        }

        internal void RecordDashEnd(Unit unit, int abilityIndex, DashEnd reason)
        {
            unit.LastDashAbility = abilityIndex;
            unit.LastDashEnd = reason;
            unit.LastDashEndTick = Tick;
            unit.DashEndSeq++;
            EmitEvent(unit.Id, SimEventKind.DashEnd, abilityIndex, reason, secondaryId: unit.DashEndSeq);
        }

        internal void RecordParry(Unit unit)
        {
            unit.LastParriedTick = Tick;
            EmitEvent(unit.Id, SimEventKind.Parry);
        }

        internal void RecordBlink(Unit unit, Vector2 from)
        {
            unit.LastBlinkFrom = from;
            unit.LastBlinkTick = Tick;
            EmitEvent(unit.Id, SimEventKind.Blink, position: from);
        }

        public Simulation(bool isAuthority = true, MapNavGrid nav = null)
        {
            projectiles = new ProjectileList(this);
            IsAuthority = isAuthority;
            Nav = nav;
        }

        public const float DefaultArenaHalfSize = 1500f;

        internal bool TryFindNavPath(Vector2 start, Vector2 goal, List<Vector2> waypoints, out Vector2 firstTarget)
        {
            waypoints?.Clear();
            if (Nav == null || !Nav.IsLoaded) { firstTarget = goal; return false; }
            return pathfinder.FindPath(Nav, start, goal, waypoints, out firstTarget);
        }

        internal Vector2 ClampBlink(Vector2 from, Vector2 desired)
        {
            if (Nav != null && Nav.IsLoaded) return Nav.ClampBlink(from, desired);
            if (Rounds.Duel.IsActive) return ClampToFallbackDuelRegion(from, desired);
            return desired;
        }

        static Vector2 ClampToFallbackDuelRegion(Vector2 from, Vector2 desired)
        {
            if (DuelState.IsInTeamLobby(0, from))
                return ClampToDuelLobbyBox(0, desired);
            if (DuelState.IsInTeamLobby(1, from))
                return ClampToDuelLobbyBox(1, desired);
            var delta = desired - MapNavGrid.DuelArenaCenter;
            float rx = MapNavGrid.DuelArenaWalkRadiusX - 24f;
            float ry = MapNavGrid.DuelArenaWalkRadiusY - 24f;
            float nx = delta.X / rx;
            float ny = delta.Y / ry;
            float n2 = nx * nx + ny * ny;
            if (n2 > 1f)
            {
                float inv = 1f / MathF.Sqrt(n2);
                return MapNavGrid.DuelArenaCenter + new Vector2(delta.X * inv, delta.Y * inv);
            }
            return desired;
        }

        internal static Vector2 ClampToDuelLobbyBox(int team, Vector2 point)
        {
            var c = MapNavGrid.DuelLobbyCenter(team);
            float half = MapNavGrid.DuelLobbyHalfSize - 24f;
            return new Vector2(Math.Clamp(point.X, c.X - half, c.X + half), Math.Clamp(point.Y, c.Y - half, c.Y + half));
        }

        public void GetArenaBounds(Vector2 referencePos, out Vector2 min, out Vector2 max)
        {
            if (Nav != null && Nav.IsLoaded)
            {
                byte zone = Nav.ZoneId(referencePos.X, referencePos.Y);
                if (zone == MapNavGrid.ZoneOutside) zone = MapNavGrid.ZoneArena;
                if (Nav.TryGetZoneWalkBounds(zone, out min, out max)) return;
            }
            if (Rounds.Duel.IsActive)
            {
                var c = MapNavGrid.DuelArenaCenter;
                min = new Vector2(c.X - MapNavGrid.DuelArenaWalkRadiusX, c.Y - MapNavGrid.DuelArenaWalkRadiusY);
                max = new Vector2(c.X + MapNavGrid.DuelArenaWalkRadiusX, c.Y + MapNavGrid.DuelArenaWalkRadiusY);
                return;
            }
            min = new Vector2(-DefaultArenaHalfSize);
            max = new Vector2(DefaultArenaHalfSize);
        }

        /// <summary>False on a client mirror: it predicts motion but never decides damage or modifiers.</summary>
        public bool IsAuthority { get; }
        public long Tick { get; private set; }
        /// <summary>Product of all active global time-slow factors (e.g. Ikki G combo), clamped to >= 0.0001.</summary>
        public float GlobalTimeScale { get; private set; } = 1f;

        /// <summary>Recomputes <see cref="GlobalTimeScale"/> and each unit's effective <see cref="Unit.TimeScale"/>.</summary>
        internal void SyncTimeScales()
        {
            EnsureAbilityCapabilities();
            float global = 1f;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                var mods = u.modifiers;
                int modCount = mods.Count;
                if (!u.IsAlive)
                {
                    float cdFactor = 1f;
                    if (u.cooldownTickRateModCount > 0)
                    {
                        for (int m = 0; m < modCount; m++)
                        {
                            float c = mods[m].CooldownTickRateMultiplier;
                            if (c != 1f) cdFactor *= Math.Max(0.01f, c);
                        }
                    }
                    u.hasGlobalTimeSlow = false;
                    u.cachedModTimeScaleFactor = 1f;
                    u.cachedCdModFactor = cdFactor;
                    u.SetEffectiveTimeScale(u.BaseTimeScale);
                    continue;
                }
                if (modCount == 0)
                {
                    u.hasGlobalTimeSlow = false;
                    u.cachedModTimeScaleFactor = 1f;
                    u.cachedCdModFactor = 1f;
                    u.SetEffectiveTimeScale(u.BaseTimeScale);
                    continue;
                }
                IGlobalTimeSlowModifier slow = null;
                float modFactor = 1f;
                float cdModFactor = 1f;
                bool checkCd = u.cooldownTickRateModCount > 0;
                for (int m = 0; m < modCount; m++)
                {
                    var mod = mods[m];
                    if (slow == null && mod is IGlobalTimeSlowModifier g) slow = g;
                    float f = mod.UnitTimeScaleFactor;
                    if (f != 1f) modFactor *= Math.Max(0.0001f, f);
                    if (checkCd)
                    {
                        float c = mod.CooldownTickRateMultiplier;
                        if (c != 1f) cdModFactor *= Math.Max(0.01f, c);
                    }
                }
                u.cachedModTimeScaleFactor = modFactor;
                u.cachedCdModFactor = cdModFactor;
                if (slow != null)
                {
                    u.hasGlobalTimeSlow = true;
                    global *= slow.GlobalTimeFactor;
                    u.SetEffectiveTimeScale(slow.PinnedOwnerTimeScale * modFactor);
                }
                else
                {
                    u.hasGlobalTimeSlow = false;
                    u.SetEffectiveTimeScale(u.BaseTimeScale * modFactor);
                }
            }
            float globalScale = Math.Max(0.0001f, global);
            GlobalTimeScale = globalScale;
            if (globalScale != 1f)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsAlive)
                    {
                        u.SetEffectiveTimeScale(u.BaseTimeScale * globalScale);
                        continue;
                    }
                    if (u.hasGlobalTimeSlow) continue;
                    u.SetEffectiveTimeScale(u.BaseTimeScale * globalScale * u.cachedModTimeScaleFactor);
                }
            }
        }

        void EnsureAbilityCapabilities()
        {
            if (cachedTopologyVersion != abilityTopologyVersion)
                RefreshCachedFlags();
        }

        void RefreshCachedFlags()
        {
            bool anyHeight = false;
            bool anyProjSpeed = false;
            bool anyBarrier = false;
            bool anyPropImpactListener = false;
            bool anyDynamic = false;
            bool anyVisIso = false;
            bool anyPropClutter = false;
            bool anyKbBlocker = false;
            dynamicTerrainSources.Clear();
            crossUnitHeightSources.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.hasHeightAbility) anyHeight = true;
                if (u.hasProjectileSpeedModifier) anyProjSpeed = true;
                if (u.hasSpatialBarrier) anyBarrier = true;
                if (u.hasMapPropImpactListener) anyPropImpactListener = true;
                if (u.hasDynamicTerrain)
                {
                    anyDynamic = true;
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a] is IDynamicTerrainAbility dt)
                            dynamicTerrainSources.Add((u, dt));
                }
                if (u.hasVisionIsolation) anyVisIso = true;
                if (u.hasPropClutterAbility) anyPropClutter = true;
                if (u.hasKnockbackBlocker) anyKbBlocker = true;
                if (u.hasCrossUnitHeightAbility)
                {
                    anyHeight = true;
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a].CanElevateOtherUnits)
                            crossUnitHeightSources.Add((u, u.abilities[a]));
                }
            }
            anyUnitHasHeightAbility = anyHeight;
            anyProjectileSpeedModifier = anyProjSpeed;
            anySpatialBarrier = anyBarrier;
            anyMapPropImpactListener = anyPropImpactListener;
            anyDynamicTerrain = anyDynamic;
            anyVisionIsolation = anyVisIso;
            anyInteractivePropBatter = anyPropClutter;
            anyKnockbackBlocker = anyKbBlocker;
            cachedTopologyVersion = abilityTopologyVersion;
        }

        /// <summary>True when running in offline Solo Training / Polygon mode (not a lobby or multiplayer match).</summary>
        public bool IsSoloSandbox { get; set; }

        /// <summary>
        /// When true, Solo Polygon exposes Tohno's 3rd Schizo route (both 50/50 auto-entry and F10 presets),
        /// Satsujinki, hero schizophrenia/Void events, and the Round 10 Tohno Mansion event card.
        /// Set to false to re-hide secret content in Solo Polygon.
        /// </summary>
        public const bool AllowSoloSecretShowcase = true;

        /// <summary>True when secret 3rd-route / Satsujinki / Mansion content is hidden/blocked in Solo Polygon.</summary>
        public bool HideSecretSoloSandboxContent => IsSoloSandbox && !AllowSoloSecretShowcase;

        /// <summary>
        /// Lua CustomCooldown.SetWtfEnabled (test panel "wtf"): no cooldown starts, and turning it on
        /// ends every running one. In snapshots, so clients predict the same.
        /// </summary>
        public bool Wtf
        {
            get => wtf;
            set
            {
                wtf = value;
                if (wtf)
                    foreach (var u in units)
                    {
                        foreach (var a in u.abilities)
                            if (a.TicksOrdinaryCooldown || a.TicksCooldownWhileDead) a.CooldownRemaining = 0f;
                        ResetOncePerRound(u);
                        for (int s = 0; s < u.inventory.Length; s++)
                            if (!u.inventory[s].IsEmpty) u.inventory[s].CooldownRemaining = 0f;
                        u.ClearItemCooldowns();
                    }
            }
        }
        bool wtf;
        public IReadOnlyList<Unit> Units => units;

        public Unit Spawn(int team, Vector2 position, float maxHealth, float moveSpeed, string loadout = null)
        {
            var unit = new Unit(units.Count, team, position, maxHealth, moveSpeed, loadout) { ownerSim = this };
            units.Add(unit);
            Loadouts.Apply(unit);
            abilityTopologyVersion++;
            RefreshCachedFlags();
            return unit;
        }

        public Unit GetUnit(int id) => id >= 0 && id < units.Count ? units[id] : null;


        public void Step()
        {
            if (IsSimulationPaused) return;
            Tick++;
            SyncTimeScales();
            BeginDashTick();
            BeginProjectileTick();
            // Check watched attacks after movement and before collisions.
            StepPassiveCooldowns();
            StepItemCooldowns();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                uint mask = u.stepAlwaysMask;
                while (mask != 0u)
                {
                    int a = TrailingZeroCount32(mask);
                    mask &= mask - 1u;
                    if (a >= u.abilities.Count) break;
                    using (Acting(u, a)) u.abilities[a].StepAlways(this, u);
                }
                if (u.hasOverflowAbilities)
                {
                    for (int a = 32; a < u.abilities.Count; a++)
                        using (Acting(u, a)) u.abilities[a].StepAlways(this, u);
                }
            }
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (!unit.IsAlive)
                {
                    float deadDt = TickDt * unit.TimeScale;
                    float deadCdDt = unit.Kind == UnitKind.Master
                        ? TickDt * (GetMasterTargetHero(unit)?.CachedCooldownTimeScale ?? unit.CachedCooldownTimeScale)
                        : TickDt * unit.CachedCooldownTimeScale;
                    for (int a = 0; a < unit.abilities.Count; a++)
                    {
                        var ab = unit.abilities[a];
                        if (ab.TicksOrdinaryCooldown && !ab.TicksCooldownWhileDead && ab.CooldownRemaining > 0f
                            && !(Rounds.Duel.IsClassic && ab is MasterAbilityBase mab && mab.IsCommonSeal))
                            ab.CooldownRemaining = ab.CooldownRemaining - deadCdDt <= Epsilon ? 0f : ab.CooldownRemaining - deadCdDt;
                    }
                    uint deadMask = unit.stepWhileDeadMask;
                    while (deadMask != 0u)
                    {
                        int a = TrailingZeroCount32(deadMask);
                        deadMask &= deadMask - 1u;
                        if (a >= unit.abilities.Count) break;
                        using (Acting(unit, a)) unit.abilities[a].StepWhileDead(this, unit, deadDt);
                    }
                    if (unit.hasOverflowAbilities)
                    {
                        for (int a = 32; a < unit.abilities.Count; a++)
                            using (Acting(unit, a)) unit.abilities[a].StepWhileDead(this, unit, deadDt);
                    }
                    if (unit.modifiers.Count > 0)
                    {
                        bool deadSync = false;
                        stepModifiers.Clear();
                        unit.modifiers.CopyTo(stepModifiers);
                        for (int m = stepModifiers.Count - 1; m >= 0; m--)
                        {
                            var mod = stepModifiers[m];
                            if (!mod.IsAttached) continue;
                            if (mod.SurvivesDeath && !mod.InfiniteDuration)
                            {
                                int modAbIdx = mod.DamageRecapAbilityIndex(mod.Caster);
                                bool remove;
                                if (modAbIdx >= 0)
                                {
                                    using (BeginAbilityDamageScope(mod.Caster, modAbIdx))
                                        remove = mod.StepModifier(this, unit, deadDt, ref deadSync);
                                }
                                else
                                {
                                    remove = mod.StepModifier(this, unit, deadDt, ref deadSync);
                                }
                                if (remove) unit.modifiers.Remove(mod);
                            }
                        }
                        stepModifiers.Clear();
                        if (deadSync) SyncTimeScales();
                    }
                }
            }
            int activeCount = units.Count;
            for (int i = 0; i < activeCount; i++)
                if (units[i].IsAlive) StepUnit(units[i]);
            StepDynamicProps();
            StepElectrifiedProps();
            StepDustTrueSightZones(TickDt);
            StepProjectiles();
            ResolveAirbornePropShields();
            ResolveSpatialBarriers();
            CheckMovingAttacks();
            ResolveAttackClashes();
            FinishProjectiles();
            FinishDashes();
            // Follow final dash positions after clashes and hits have resolved.
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                uint followMask = unit.followAfterDashesMask;
                while (followMask != 0u)
                {
                    int a = TrailingZeroCount32(followMask);
                    followMask &= followMask - 1u;
                    if (a >= unit.abilities.Count) break;
                    using (BeginAbilityDamageScope(unit, a))
                        unit.abilities[a].FollowAfterDashes(this, unit);
                }
                if (unit.hasOverflowAbilities)
                {
                    for (int a = 32; a < unit.abilities.Count; a++)
                    {
                        using (BeginAbilityDamageScope(unit, a))
                            unit.abilities[a].FollowAfterDashes(this, unit);
                    }
                }
            }
            int drop = 0;
            while (drop < events.Count && Tick - events[drop].Tick > EventRetentionTicks) drop++;
            if (drop > 0) events.RemoveRange(0, drop);
            ExecutePendingWorldRewind();
            if (!Rounds.Enabled || !Rounds.MatchEnded) Rounds.StepWardStock(TickDt);
            StepRound();
            if (IsAuthority && (Dummy.Enabled || Dummy.EnemyCombatLevel != TrainingLevelMode.Auto)) Dummy.Step(this);
            ValidateWorldRewindPhase();
            RecordHistory();
        }

        void ResolveSpatialBarriers()
        {
            EnsureAbilityCapabilities();
            if (!anySpatialBarrier) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.hasSpatialBarrier) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a] is ISpatialBarrierAbility barrier)
                    {
                        using (BeginAbilityDamageScope(u, a))
                            barrier.ResolveSpatialBarrier(this, u);
                    }
                }
            }
        }

        internal bool HasActiveTerrainBypass(Unit mover)
        {
            if (mover == null) return false;
            if (BuildingRiftGeometry.CanAccessBuildingRifts(mover))
            {
                for (int i = 0; i < units.Count; i++)
                    if (BuildingRiftModifier.Of(units[i])?.HasActiveRifts == true)
                        return true;
            }
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.HasTerrainBypassFor(u, mover)) return true;
            }
            return false;
        }

        internal bool IsPointInTerrainBypass(Unit mover, Vector2 point)
        {
            if (mover == null) return false;
            if (BuildingRiftGeometry.CanAccessBuildingRifts(mover))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (BuildingRiftModifier.Of(units[i]) is BuildingRiftModifier brm && brm.HasActiveRifts
                        && BuildingRiftGeometry.IsPointInRifts(brm.Rifts, point))
                        return true;
                }
            }
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.IsPointInTerrainBypass(u, mover, point)) return true;
            }
            return false;
        }

        internal bool TrySlideAlongTerrainBypass(Unit mover, Vector2 from, Vector2 goal, float budget, out Vector2 next)
        {
            next = from;
            if (mover == null) return false;
            if (BuildingRiftGeometry.CanAccessBuildingRifts(mover))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (BuildingRiftModifier.Of(units[i]) is BuildingRiftModifier brm && brm.HasActiveRifts
                        && BuildingRiftGeometry.TrySlideAlongRifts(brm.Rifts, from, goal, budget, out next, Nav))
                        return true;
                }
            }
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.TrySlideAlongTerrainBypass(u, mover, from, goal, budget, out next)) return true;
            }
            return false;
        }

        internal bool TryBuildTerrainBypassPath(Unit mover, Vector2 from, Vector2 goal, List<Vector2> outWaypoints)
        {
            if (mover == null) return false;
            if (BuildingRiftGeometry.CanAccessBuildingRifts(mover))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (BuildingRiftModifier.Of(units[i]) is BuildingRiftModifier brm && brm.HasActiveRifts
                        && BuildingRiftGeometry.TryBuildRiftBypassPath(this, brm.Rifts, from, goal, outWaypoints))
                        return true;
                }
            }
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.TryBuildTerrainBypassPath(this, u, mover, from, goal, outWaypoints)) return true;
            }
            return false;
        }

        internal bool CanDirectTraverseWithTerrainBypass(Unit mover, Vector2 from, Vector2 to)
        {
            if (mover == null || Nav == null || !Nav.IsLoaded || !HasActiveTerrainBypass(mover)) return false;
            byte zone = ResolveUnitZone(from);
            if (!IsPointInTerrainBypass(mover, to) && Nav.IsExterior(to.X, to.Y, zone)) return false;
            var delta = to - from;
            float dist = delta.Length();
            if (dist <= 1f) return IsPointInTerrainBypass(mover, to) || Nav.IsWalkablePoint(to.X, to.Y);
            int steps = Math.Max(2, (int)MathF.Ceiling(dist / 28f));
            bool touchedBypass = IsPointInTerrainBypass(mover, from) || IsPointInTerrainBypass(mover, to);
            Vector2 prev = from;
            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps;
                var p = from + delta * t;
                bool inBypass = IsPointInTerrainBypass(mover, p);
                if (inBypass)
                {
                    touchedBypass = true;
                }
                else if (Nav.IsExterior(p.X, p.Y, zone)
                    || !Nav.IsWalkablePoint(p.X, p.Y)
                    || (!IsPointInTerrainBypass(mover, prev) && !Nav.TraceSegment(prev, p, out _)))
                {
                    return false;
                }
                prev = p;
            }
            return touchedBypass;
        }

        internal bool TryCarveTerrainBypassOnDash(Unit mover, DashState dash, Vector2 from, Vector2 wallStop, Vector2 dir)
        {
            if (mover == null || dash == null) return false;
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            if (count == 0) return false;
            Ability dashAbility = dash.AbilityIndex >= 0 && dash.AbilityIndex < mover.abilities.Count
                ? mover.abilities[dash.AbilityIndex]
                : null;
            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.TryCarveTerrainBypassOnDash(this, u, mover, dashAbility, from, wallStop, dir))
                    return true;
            }
            return false;
        }

        internal bool TraceDashSegmentWithTerrainBypass(Unit mover, Vector2 from, Vector2 to, out Vector2 lastFree)
        {
            if (Nav == null || !Nav.IsLoaded) { lastFree = to; return true; }
            if (Nav.TraceDashSegment(from, to, out lastFree))
                return true;
            if (mover == null || !HasActiveTerrainBypass(mover))
                return false;

            byte zone = ResolveUnitZone(from);
            var delta = to - from;
            float dist = delta.Length();
            if (dist <= 1f)
            {
                if (IsPointInTerrainBypass(mover, to) || (!Nav.IsExterior(to.X, to.Y, zone) && Nav.IsDashTraversablePoint(to.X, to.Y)))
                {
                    lastFree = to;
                    return true;
                }
                lastFree = from;
                return false;
            }

            int steps = Math.Max(2, (int)MathF.Ceiling(dist / 24f));
            Vector2 prev = from;
            bool prevInBypass = IsPointInTerrainBypass(mover, prev);
            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps;
                var p = from + delta * t;
                bool inBypass = IsPointInTerrainBypass(mover, p);
                if (inBypass)
                {
                    prev = p;
                    prevInBypass = true;
                    continue;
                }
                if (Nav.IsExterior(p.X, p.Y, zone))
                {
                    lastFree = prev;
                    return false;
                }
                if (Nav.IsDashTraversablePoint(p.X, p.Y) && (prevInBypass || Nav.TraceDashSegment(prev, p, out _)))
                {
                    prev = p;
                    prevInBypass = false;
                    continue;
                }
                if (!prevInBypass && Nav.TraceDashSegment(prev, p, out var partial))
                    lastFree = partial;
                else
                    lastFree = prev;
                return false;
            }

            lastFree = to;
            return true;
        }

        internal bool TraceDynamicObstacleSegment(Unit mover, Vector2 from, Vector2 to, float moverRadius, out Vector2 safe, out Vector2 normal)
        {
            safe = to;
            normal = Vector2.Zero;
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            if (count == 0) return false;
            if (mover != null && (mover.HasFreePathing || mover.IsComboProtected || mover.IsComboAnchored || IsPointInTerrainBypass(mover, from) || IsPointInTerrainBypass(mover, to)))
                return false;

            bool hitAny = false;
            float bestDistSq = float.PositiveInfinity;
            var bestSafe = to;
            var bestNormal = Vector2.Zero;
            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.HasDynamicObstacles
                    && dt.TraceDynamicObstacle(this, u, mover, from, to, moverRadius, out var candSafe, out var candNormal))
                {
                    float dSq = Vector2.DistanceSquared(from, candSafe);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestSafe = candSafe;
                        bestNormal = candNormal;
                        hitAny = true;
                    }
                }
            }
            if (!hitAny) return false;
            safe = bestSafe;
            normal = bestNormal;
            return true;
        }

        internal bool IsPointBlockedByDynamicObstacle(Unit mover, Vector2 point, float moverRadius)
        {
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            if (count == 0) return false;
            if (mover != null && (mover.HasFreePathing || mover.IsComboProtected || mover.IsComboAnchored || IsPointInTerrainBypass(mover, point)))
                return false;

            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.HasDynamicObstacles && dt.IsPointInsideDynamicObstacle(u, mover, point, moverRadius))
                    return true;
            }
            return false;
        }

        internal bool TryBreachDynamicObstacles(Unit mover, Vector2 from, Vector2 to, float moverRadius, int attackLevel, int attackLevelClampDelta = 0)
        {
            if (mover == null || attackLevel <= 0) return false;
            EnsureAbilityCapabilities();
            int count = dynamicTerrainSources.Count;
            if (count == 0) return false;
            bool breached = false;
            for (int i = 0; i < count; i++)
            {
                var (u, dt) = dynamicTerrainSources[i];
                if (dt.HasDynamicObstacles
                    && dt.TryBreachDynamicObstacle(this, u, mover, from, to, moverRadius, attackLevel, attackLevelClampDelta))
                    breached = true;
            }
            return breached;
        }

        Vector2 ResolveDynamicWalkStep(Unit unit, Vector2 from, Vector2 desired, out bool blockedByObstacle, out Vector2 obstacleNormal)
        {
            blockedByObstacle = false;
            obstacleNormal = Vector2.Zero;
            if (!TraceDynamicObstacleSegment(unit, from, desired, HullRadius * 0.72f, out var safe, out var norm))
                return desired;
            blockedByObstacle = true;
            obstacleNormal = norm;
            var remaining = desired - safe;
            if (remaining.LengthSquared() > 1e-4f && norm.LengthSquared() > 1e-6f)
            {
                var tangent = new Vector2(-norm.Y, norm.X);
                float slide = Vector2.Dot(remaining, tangent);
                if (MathF.Abs(slide) > 1e-3f)
                {
                    var slidCand = safe + tangent * slide;
                    bool navOk = Nav == null || !Nav.IsLoaded || Nav.TraceSegment(safe, slidCand, out slidCand);
                    if (navOk)
                    {
                        if (!TraceDynamicObstacleSegment(unit, safe, slidCand, HullRadius * 0.72f, out var slideSafe, out _))
                            return slidCand;
                        if (Vector2.DistanceSquared(safe, slideSafe) > 1e-4f)
                            return slideSafe;
                    }
                }
            }
            return safe;
        }

        void StepItemCooldowns()
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Hero) continue;
                float dt = TickDt * u.CachedCooldownTimeScale;
                for (int s = 0; s < u.inventory.Length; s++)
                {
                    if (u.inventory[s].IsEmpty) continue;
                    if (u.inventory[s].CooldownRemaining > 0f)
                        u.inventory[s].CooldownRemaining = u.inventory[s].CooldownRemaining - dt <= Epsilon
                            ? 0f
                            : u.inventory[s].CooldownRemaining - dt;
                    if (u.inventory[s].RefundRemaining > 0f)
                    {
                        u.inventory[s].RefundRemaining = u.inventory[s].RefundRemaining - TickDt <= Epsilon
                            ? 0f : u.inventory[s].RefundRemaining - TickDt;
                        if (u.inventory[s].RefundRemaining <= 0f) { u.inventory[s].RefundCharges = 0; u.inventory[s].RefundUnitCost = 0; }
                    }
                }
                ulong cdMask = u.activeItemCooldownMask;
                while (cdMask != 0UL)
                {
                    int id = TrailingZeroCount64(cdMask);
                    cdMask &= cdMask - 1UL;
                    float rem = u.itemCooldowns[id];
                    if (rem > 0f)
                        u.itemCooldowns[id] = rem - dt <= Epsilon ? 0f : rem - dt;
                    else
                        u.activeItemCooldownMask &= ~(1UL << id);
                }
                for (int id = 64; id < u.itemCooldowns.Length; id++)
                {
                    float rem = u.itemCooldowns[id];
                    if (rem > 0f)
                        u.itemCooldowns[id] = rem - dt <= Epsilon ? 0f : rem - dt;
                }
            }
        }

        void StepUnit(Unit unit)
        {
            // Every duration runs on the unit's own clock, so a time-scale change never makes it jump.
            float dt = TickDt * unit.TimeScale;

            if (unit.modifiers.Count > 0)
            {
                bool syncTime = false;
                stepModifiers.Clear();
                unit.modifiers.CopyTo(stepModifiers);
                for (int i = stepModifiers.Count - 1; i >= 0; i--)
                {
                    var m = stepModifiers[i];
                    if (m.InfiniteDuration || !m.IsAttached) continue;
                    int modAbIdx = m.DamageRecapAbilityIndex(m.Caster);
                    if (modAbIdx >= 0)
                    {
                        bool remove;
                        using (Acting(m.Caster, modAbIdx)) remove = m.StepModifier(this, unit, dt, ref syncTime);
                        if (remove) unit.modifiers.Remove(m);
                    }
                    else if (m.StepModifier(this, unit, dt, ref syncTime))
                        unit.modifiers.Remove(m);
                }
                stepModifiers.Clear();
                if (syncTime) SyncTimeScales();
                if (!unit.IsAlive) return;
            }
            float cdDt = unit.Kind == UnitKind.Master
                ? TickDt * (GetMasterTargetHero(unit)?.CachedCooldownTimeScale ?? unit.CachedCooldownTimeScale)
                : TickDt * unit.CachedCooldownTimeScale;
            foreach (var a in unit.abilities)
                if (a.TicksOrdinaryCooldown && a.CooldownRemaining > 0f
                    && !(Rounds.Duel.IsClassic && a is MasterAbilityBase mab && mab.IsCommonSeal))
                    a.CooldownRemaining = a.CooldownRemaining - cdDt <= Epsilon ? 0f : a.CooldownRemaining - cdDt;
            if (unit.LockRemaining > 0f) unit.LockRemaining = unit.LockRemaining - dt <= Epsilon ? 0f : unit.LockRemaining - dt;
            if (unit.postCooldownModifierCount > 0)
            {
                for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                    if (i < unit.modifiers.Count) unit.modifiers[i].StepPostCooldown(this, unit);
            }
            if (unit.IsHeroCombatant && unit.WardAttackCooldown > 0f)
                unit.WardAttackCooldown = unit.WardAttackCooldown - dt <= Epsilon ? 0f : unit.WardAttackCooldown - dt;
            uint stepMask = unit.stepAbilityMask;
            while (stepMask != 0u)
            {
                int i = TrailingZeroCount32(stepMask);
                stepMask &= stepMask - 1u;
                if (i >= unit.abilities.Count) break;
                var ab = unit.abilities[i];
                var prePos = unit.Position;
                using (Acting(unit, i)) ab.StepAbility(this, unit, dt, cdDt);
                if (unit.Position != prePos && unit.IsRooted && !ab.IsComboFor(unit) && !unit.IsComboAnchored
                    && unit.LastTeleportTick != Tick && unit.LastBlinkTick != Tick)
                    unit.Position = prePos;
            }
            if (unit.hasOverflowAbilities)
            {
                for (int i = 32; i < unit.abilities.Count; i++)
                {
                    var ab = unit.abilities[i];
                    var prePos = unit.Position;
                    using (Acting(unit, i)) ab.StepAbility(this, unit, dt, cdDt);
                    if (unit.Position != prePos && unit.IsRooted && !ab.IsComboFor(unit) && !unit.IsComboAnchored
                        && unit.LastTeleportTick != Tick && unit.LastBlinkTick != Tick)
                        unit.Position = prePos;
                }
            }

            // A knockback moves the unit even while stunned, on its caster's clock.
            bool knocked = unit.Knockback != null;
            if (knocked)
            {
                StepKnockback(unit, unit.Knockback);
                if (!unit.IsAlive) return;
            }

            if (IsEffectivelyStunned(unit))
            {
                // Source rule: a stun-interrupted cast still pays its full cooldown.
                if (unit.Casting != null) CancelCast(unit, startCooldown: true);
                DropStunnedOrders(unit);
                unit.ClearPendingItem();
                unit.ClearPendingCast();
                unit.MoveTarget = null;
                unit.AttackWardId = -1;
                unit.AttackSwingRemaining = 0f;
                RemoveVisibleVanishStep(unit);
                for (int i = 0; i < unit.abilities.Count; i++)
                {
                    using (BeginAbilityDamageScope(unit, i))
                        unit.abilities[i].OnOwnerStunned(this, unit, subTick: false);
                }
                EndDash(unit, DashEnd.Stunned);
                ReplayBufferedOrder(unit);
                return;
            }

            if (unit.Kind == UnitKind.Master && unit.MasterState != MasterState.Active) return;

            if (!unit.MasterCastFacingLocked) Turn(unit, dt);
            uint postTurnMask = unit.stepPostTurnMask;
            while (postTurnMask != 0u)
            {
                int i = TrailingZeroCount32(postTurnMask);
                postTurnMask &= postTurnMask - 1u;
                if (i >= unit.abilities.Count) break;
                var ab = unit.abilities[i];
                var prePos = unit.Position;
                bool stopped;
                using (BeginAbilityDamageScope(unit, i))
                    stopped = ab.StepPostTurn(this, unit, dt);
                if (unit.Position != prePos && unit.IsRooted && !ab.IsComboFor(unit) && !unit.IsComboAnchored
                    && unit.LastTeleportTick != Tick && unit.LastBlinkTick != Tick)
                    unit.Position = prePos;
                if (stopped) return;
            }
            if (unit.hasOverflowAbilities)
            {
                for (int i = 32; i < unit.abilities.Count; i++)
                {
                    var ab = unit.abilities[i];
                    var prePos = unit.Position;
                    bool stopped;
                    using (BeginAbilityDamageScope(unit, i))
                        stopped = ab.StepPostTurn(this, unit, dt);
                    if (unit.Position != prePos && unit.IsRooted && !ab.IsComboFor(unit) && !unit.IsComboAnchored
                        && unit.LastTeleportTick != Tick && unit.LastBlinkTick != Tick)
                        unit.Position = prePos;
                    if (stopped) return;
                }
            }

            if (ReplayBufferedOrder(unit)) return;

            if (unit.Casting != null && unit.Casting.AllowsMovementDuringCastFor(unit))
            {
                if (!unit.Casting.CanCompleteCast(this, unit, unit.CastTarget))
                {
                    AbortInvalidCast(unit, unit.Casting, unit.CastTarget);
                }
                else
                {
                    float castDt = TickDt * unit.TimeScaleFor(TimeChannel.Cast) * unit.Casting.CastRateMultiplier(unit);
                    unit.CastRemaining -= castDt;
                    if (unit.CastRemaining <= Epsilon)
                    {
                        var ability = unit.Casting;
                        unit.Casting = null;
                        Complete(unit, ability, unit.CastTarget);
                    }
                }
                if (!unit.IsAlive || IsEffectivelyStunned(unit)) return;
            }

            if (unit.IsRooted && unit.Dash != null && !IsRootImmuneDash(unit, unit.Dash))
            {
                EndDash(unit, DashEnd.Interrupted);
            }
            else if (!knocked && unit.Dash != null)
            {
                MoveDash(unit, unit.Dash, TickDt * unit.TimeScaleFor(TimeChannel.Dash) * unit.DashSpeedMultiplier * unit.Dash.Clock.Advance(this));
                return;
            }

            if (unit.Casting != null && !unit.Casting.AllowsMovementDuringCastFor(unit))
            {
                if (!unit.Casting.CanCompleteCast(this, unit, unit.CastTarget))
                {
                    AbortInvalidCast(unit, unit.Casting, unit.CastTarget);
                    return;
                }
                float castDt = TickDt * unit.TimeScaleFor(TimeChannel.Cast) * unit.Casting.CastRateMultiplier(unit);
                unit.CastRemaining -= castDt;
                if (unit.CastRemaining <= Epsilon)
                {
                    var ability = unit.Casting;
                    unit.Casting = null;
                    Complete(unit, ability, unit.CastTarget);
                }
                return;
            }

            if (unit.Casting == null)
            {
                if (StepPendingItem(unit)) return;

                if (StepPendingCast(unit)) return;

                if (unit.IsHeroCombatant && unit.AttackWardId >= 0 && StepWardAttack(unit, dt))
                    return;
            }

            // shortcut: units move while still turning; Dota waits until they face within ~11 degrees.
            if (unit.IsRooted)
                unit.MoveTarget = null;
            else if (!knocked && unit.MoveTarget.HasValue && (unit.Casting == null || !unit.HasActionBlocker))
                StepMove(unit, dt);
        }

        void StepMove(Unit unit, float dt)
        {
            float budget = unit.CurrentMoveSpeed * dt;
            if (Nav == null || !Nav.IsLoaded)
            {
                var goal = unit.MoveTarget.Value;
                if (!TryDirection(unit.Position, goal, out var dir, out double dist))
                {
                    unit.MoveTarget = null;
                    return;
                }
                if ((!HasFirstPersonMode(unit) || Rounds.Duel.IsTriadArena) && !unit.MasterDirectFacingMove && !IsInVoidTrial(unit)) Face(unit, dir, instant: false);
                bool arrived = dist <= budget;
                var desired = arrived ? goal : unit.Position + dir * budget;
                var obsResolved = ResolveDynamicWalkStep(unit, unit.Position, desired, out bool blockedByObs, out _);
                bool goalOccupied = IsGoalOccupiedByBlockingUnit(unit, obsResolved, goal);
                var resolved = ResolveWalkHullStep(unit, unit.Position, obsResolved, out bool blockedByHull, !goalOccupied);
                float movedNoNav = Vector2.Distance(unit.Position, resolved);
                unit.Position = resolved;
                if ((arrived && !blockedByHull && !blockedByObs) || (blockedByHull && goalOccupied) || (blockedByObs && movedNoNav <= 1e-4f))
                    unit.MoveTarget = null;
                return;
            }

            if (unit.HasFreePathing)
            {
                StepFreePathMove(unit, dt, budget);
                return;
            }

            var fpMode = ActiveFirstPersonMode(unit);
            if (fpMode?.TryStepAirMove(Nav, unit, budget) == true) return;

            bool onTerrainBypass = IsPointInTerrainBypass(unit, unit.Position);
            if (!onTerrainBypass && !Nav.IsWalkablePoint(unit.Position.X, unit.Position.Y))
                unit.Position = SettleOnNav(unit.Position);

            bool repathedThisTick = false;
            while (budget > Epsilon && unit.MoveTarget is Vector2 goal)
            {
                if (!TryDirection(unit.Position, goal, out var dir, out double dist))
                {
                    AdvanceMoveWaypoint(unit);
                    continue;
                }
                if ((fpMode == null || Rounds.Duel.IsTriadArena) && !unit.MasterDirectFacingMove && !IsInVoidTrial(unit)) Face(unit, dir, instant: false);
                bool arrived = dist <= budget;
                var desired = arrived ? goal : unit.Position + dir * budget;
                bool desiredInBypass = IsPointInTerrainBypass(unit, desired);
                if (onTerrainBypass || desiredInBypass)
                {
                    byte zone = ResolveUnitZone(unit.Position);
                    if (desiredInBypass || (!Nav.IsExterior(desired.X, desired.Y, zone) && Nav.IsWalkablePoint(desired.X, desired.Y)))
                    {
                        var from = unit.Position;
                        bool goalOccupied = unit.moveWaypoints.Count == 0 && IsGoalOccupiedByBlockingUnit(unit, desired, goal);
                        var resolved = ResolveWalkHullStep(unit, from, desired, out bool blockedByHull, !goalOccupied);
                        unit.Position = resolved;
                        onTerrainBypass = IsPointInTerrainBypass(unit, unit.Position);
                        budget -= (float)Math.Min(dist, budget);
                        if (arrived && !blockedByHull) AdvanceMoveWaypoint(unit);
                        else if (blockedByHull && goalOccupied) unit.MoveTarget = null;
                        if (Vector2.DistanceSquared(from, resolved) <= 1e-6f || unit.MoveTarget == null) break;
                        continue;
                    }
                    if (onTerrainBypass)
                    {
                        // Smoothly slide along the erased corridor toward the goal so diagonal clicks never snag on walls.
                        if (TrySlideAlongTerrainBypass(unit, unit.Position, goal, budget, out var corridorNext)
                            && (IsPointInTerrainBypass(unit, corridorNext) || !Nav.IsExterior(corridorNext.X, corridorNext.Y, zone)))
                        {
                            float movedC = Vector2.Distance(unit.Position, corridorNext);
                            unit.Position = corridorNext;
                            onTerrainBypass = IsPointInTerrainBypass(unit, unit.Position);
                            budget = MathF.Max(0f, budget - movedC);
                            if (Vector2.DistanceSquared(unit.Position, goal) <= 12f * 12f)
                                AdvanceMoveWaypoint(unit);
                            if (movedC <= 1e-4f) break;
                            continue;
                        }
                        var candX = new Vector2(desired.X, unit.Position.Y);
                        var candY = new Vector2(unit.Position.X, desired.Y);
                        bool okX = MathF.Abs(desired.X - unit.Position.X) > 1e-4f
                            && (IsPointInTerrainBypass(unit, candX) || (!Nav.IsExterior(candX.X, candX.Y, zone) && Nav.IsWalkablePoint(candX.X, candX.Y)));
                        bool okY = MathF.Abs(desired.Y - unit.Position.Y) > 1e-4f
                            && (IsPointInTerrainBypass(unit, candY) || (!Nav.IsExterior(candY.X, candY.Y, zone) && Nav.IsWalkablePoint(candY.X, candY.Y)));
                        if (okX || okY)
                        {
                            var chosen = okX && okY
                                ? (Vector2.DistanceSquared(candX, goal) <= Vector2.DistanceSquared(candY, goal) ? candX : candY)
                                : (okX ? candX : candY);
                            unit.Position = chosen;
                            onTerrainBypass = IsPointInTerrainBypass(unit, unit.Position);
                            break;
                        }
                        if (unit.moveWaypoints.Count > 0)
                        {
                            AdvanceMoveWaypoint(unit);
                            continue;
                        }
                        unit.MoveTarget = null;
                        break;
                    }
                }
                if (Nav.TraceSegment(unit.Position, desired, out var safe))
                {
                    var from = unit.Position;
                    var stepDesired = ResolveDynamicWalkStep(unit, from, desired, out bool blockedByObs, out _);
                    bool goalOccupied = unit.moveWaypoints.Count == 0 && IsGoalOccupiedByBlockingUnit(unit, stepDesired, goal);
                    var resolved = ResolveWalkHullStep(unit, from, stepDesired, out bool blockedByHull, !goalOccupied);
                    unit.Position = resolved;
                    float moved = Vector2.Distance(from, resolved);
                    budget -= (float)Math.Min(dist, budget);
                    if (arrived && !blockedByHull && !blockedByObs) AdvanceMoveWaypoint(unit);
                    else if (blockedByObs)
                    {
                        if (moved <= 1e-4f) unit.MoveTarget = null;
                        break;
                    }
                    else if (blockedByHull)
                    {
                        if (unit.moveWaypoints.Count > 0
                            && (Nav.LineFreeForPath(unit.Position, unit.moveWaypoints[0])
                                || (Vector2.DistanceSquared(unit.Position, goal) <= (HullRadius * 2f + 16f) * (HullRadius * 2f + 16f)
                                    && IsGoalOccupiedByBlockingUnit(unit, stepDesired, goal))))
                        {
                            AdvanceMoveWaypoint(unit);
                        }
                        else if (goalOccupied) unit.MoveTarget = null;
                        if (moved <= 1e-4f || unit.MoveTarget == null) break;
                    }
                }
                else
                {
                    var from = unit.Position;
                    var stepSafe = ResolveDynamicWalkStep(unit, from, safe, out bool blockedByObs, out _);
                    bool goalOccupied = unit.moveWaypoints.Count == 0 && IsGoalOccupiedByBlockingUnit(unit, stepSafe, goal);
                    var resolvedSafe = ResolveWalkHullStep(unit, from, stepSafe, out bool blockedByHull, !goalOccupied);
                    unit.Position = resolvedSafe;
                    float moved = Vector2.Distance(from, resolvedSafe);
                    budget = MathF.Max(0f, budget - moved);

                    if (blockedByObs)
                    {
                        if (moved <= 1e-4f) unit.MoveTarget = null;
                        break;
                    }

                    if (unit.moveWaypoints.Count > 0)
                    {
                        if (Vector2.DistanceSquared(unit.Position, goal) <= 4f * 4f
                            || Nav.LineFreeForPath(unit.Position, unit.moveWaypoints[0]))
                        {
                            AdvanceMoveWaypoint(unit);
                            continue;
                        }
                        if (!repathedThisTick)
                        {
                            repathedThisTick = true;
                            var finalGoal = unit.moveWaypoints[unit.moveWaypoints.Count - 1];
                            unit.moveWaypoints.Clear();
                            if (HasActiveTerrainBypass(unit)
                                && TryBuildTerrainBypassPath(unit, unit.Position, finalGoal, unit.moveWaypoints)
                                && unit.moveWaypoints.Count > 0)
                            {
                                unit.MoveTarget = unit.moveWaypoints[0];
                                unit.moveWaypoints.RemoveAt(0);
                                continue;
                            }
                            if (pathfinder.FindPath(Nav, unit.Position, finalGoal, unit.moveWaypoints, out var newFirst))
                            {
                                unit.MoveTarget = newFirst;
                                continue;
                            }
                            unit.MoveTarget = null;
                            break;
                        }
                    }

                    if (TrySlideMove(unit, goal - unit.Position, budget, out var slid))
                    {
                        var beforeSlide = unit.Position;
                        bool slideGoalOcc = unit.moveWaypoints.Count == 0 && IsGoalOccupiedByBlockingUnit(unit, slid, goal);
                        unit.Position = ResolveWalkHullStep(unit, beforeSlide, slid, out _, !slideGoalOcc);
                        moved += Vector2.Distance(beforeSlide, unit.Position);
                        if (moved <= 1e-4f) unit.MoveTarget = null;
                        break;
                    }
                    if (moved <= 1e-4f && (!blockedByHull || goalOccupied))
                        unit.MoveTarget = null;
                    break;
                }
            }
        }

        void StepFreePathMove(Unit unit, float dt, float budget)
        {
            unit.moveWaypoints.Clear();
            if (!(unit.MoveTarget is Vector2 goal)) return;
            if (!TryDirection(unit.Position, goal, out var dir, out double dist))
            {
                unit.MoveTarget = null;
                return;
            }
            if ((!HasFirstPersonMode(unit) || Rounds.Duel.IsTriadArena) && !unit.MasterDirectFacingMove && !IsInVoidTrial(unit)) Face(unit, dir, instant: false);
            bool arrived = dist <= budget;
            var desired = arrived ? goal : unit.Position + dir * budget;
            byte zone = ResolveUnitZone(unit.Position);
            if (!Nav.IsExterior(desired.X, desired.Y, zone))
            {
                unit.Position = desired;
                if (arrived) unit.MoveTarget = null;
                return;
            }
            var candX = new Vector2(desired.X, unit.Position.Y);
            var candY = new Vector2(unit.Position.X, desired.Y);
            bool okX = MathF.Abs(desired.X - unit.Position.X) > 1e-4f && !Nav.IsExterior(candX.X, candX.Y, zone);
            bool okY = MathF.Abs(desired.Y - unit.Position.Y) > 1e-4f && !Nav.IsExterior(candY.X, candY.Y, zone);
            if (okX && okY)
                unit.Position = Vector2.DistanceSquared(candX, goal) <= Vector2.DistanceSquared(candY, goal) ? candX : candY;
            else if (okX)
                unit.Position = candX;
            else if (okY)
                unit.Position = candY;
            else
                unit.MoveTarget = null;
        }

        byte ResolveUnitZone(Vector2 pos)
        {
            if (Nav == null || !Nav.IsLoaded) return MapNavGrid.ZoneArena;
            byte zone = Nav.ZoneId(pos.X, pos.Y);
            if (zone != MapNavGrid.ZoneOutside) return zone;
            var free = Nav.NearestFree(pos, MapNavGrid.ZoneOutside);
            byte freeZone = Nav.ZoneId(free.X, free.Y);
            return freeZone != MapNavGrid.ZoneOutside ? freeZone : MapNavGrid.ZoneArena;
        }

        internal void SettleAfterFreePathing(Unit unit)
        {
            if (unit == null || !unit.IsAlive) return;
            var savedMove = unit.MoveTarget;
            unit.Position = FindClearSpace(unit, SettleOnNav(unit.Position));
            if (savedMove is Vector2 goal && Nav != null && Nav.IsLoaded)
            {
                unit.moveWaypoints.Clear();
                if (pathfinder.FindPath(Nav, unit.Position, goal, unit.moveWaypoints, out var firstTarget))
                    unit.MoveTarget = firstTarget;
                else
                    unit.MoveTarget = null;
            }
        }

        static void AdvanceMoveWaypoint(Unit unit)
        {
            if (unit.moveWaypoints.Count > 0)
            {
                var next = unit.moveWaypoints[0];
                unit.moveWaypoints.RemoveAt(0);
                unit.MoveTarget = next;
            }
            else
            {
                unit.MoveTarget = null;
            }
        }

        bool TrySlideMove(Unit unit, Vector2 remainingDelta, float stepBudget, out Vector2 slid)
        {
            if (stepBudget <= 1e-4f)
            {
                slid = unit.Position;
                return false;
            }
            Vector2 best = unit.Position;
            float bestDistSq = 0f;

            void ConsiderCandidate(Vector2 target)
            {
                var end = Nav.TraceSegment(unit.Position, target, out var safe) ? target : safe;
                if (TraceDynamicObstacleSegment(unit, unit.Position, end, HullRadius * 0.72f, out var obsSafe, out _))
                    end = obsSafe;
                float d2 = Vector2.DistanceSquared(unit.Position, end);
                if (d2 > bestDistSq)
                {
                    bestDistSq = d2;
                    best = end;
                }
            }

            if (MathF.Abs(remainingDelta.X) > 1e-4f)
                ConsiderCandidate(new Vector2(unit.Position.X + MathF.Sign(remainingDelta.X) * Math.Min(MathF.Abs(remainingDelta.X), stepBudget), unit.Position.Y));
            if (MathF.Abs(remainingDelta.Y) > 1e-4f)
                ConsiderCandidate(new Vector2(unit.Position.X, unit.Position.Y + MathF.Sign(remainingDelta.Y) * Math.Min(MathF.Abs(remainingDelta.Y), stepBudget)));

            if (bestDistSq <= 1e-4f && remainingDelta.LengthSquared() > 1e-6f)
            {
                var dir = Vector2.Normalize(remainingDelta);
                ReadOnlySpan<float> cosVals = stackalloc float[] { 0.8660254f, 0.70710678f, 0.5f, 0.25881905f };
                ReadOnlySpan<float> sinVals = stackalloc float[] { 0.5f, 0.70710678f, 0.8660254f, 0.96592583f };
                for (int i = 0; i < cosVals.Length; i++)
                {
                    float c = cosVals[i], s = sinVals[i];
                    var left = new Vector2(dir.X * c - dir.Y * s, dir.X * s + dir.Y * c);
                    var right = new Vector2(dir.X * c + dir.Y * s, -dir.X * s + dir.Y * c);
                    ConsiderCandidate(unit.Position + left * (stepBudget * c));
                    ConsiderCandidate(unit.Position + right * (stepBudget * c));
                }
            }

            slid = best;
            return bestDistSq > 1e-4f;
        }

        void StepKnockback(Unit unit, KnockbackState k)
        {
            var owner = GetUnit(k.ClockOwnerId) ?? unit;
            if (owner != unit && AreHostile(owner, unit))
                unit.LastHostileForcedMoveTick = Tick;
            var sourceAbility = k.SourceAbilityIndex >= 0 && owner != null && k.SourceAbilityIndex < owner.abilities.Count
                ? owner.abilities[k.SourceAbilityIndex]
                : null;
            k.Elapsed += TickDt * owner.TimeScale;
            float progress = Math.Min(1f, k.Elapsed / k.Duration);
            float horizProgress = sourceAbility != null
                ? Math.Clamp(sourceAbility.EvaluateKnockbackHorizontalProgress(progress), 0f, 1f)
                : progress;
            var desired = k.Start + (k.End - k.Start) * horizProgress;
            var prevPos = unit.Position;
            if (k.PassThroughTerrain)
            {
                if (Nav != null && Nav.IsLoaded && k.StartZone != MapNavGrid.ZoneOutside)
                {
                    bool endInZone = Nav.IsWalkablePoint(k.End.X, k.End.Y) && Nav.ZoneId(k.End.X, k.End.Y) == k.StartZone;
                    bool outOfBounds = endInZone
                        ? (Nav.TryGetZoneWalkBounds(k.StartZone, out var zMin, out var zMax)
                            && (desired.X < zMin.X || desired.X > zMax.X || desired.Y < zMin.Y || desired.Y > zMax.Y))
                        : Nav.IsExterior(desired.X, desired.Y, k.StartZone);
                    if (outOfBounds)
                    {
                        unit.Position = SettleOnNav(unit.Position, k.StartZone, k.StartComponent);
                        unit.Knockback = null;
                        SettleUnit(unit);
                        return;
                    }
                }
            }
            else if (Vector2.DistanceSquared(prevPos, desired) > 1e-6f
                && TraceDynamicObstacleSegment(unit, prevPos, desired, HullRadius * 0.65f, out var obsSafe, out _))
            {
                unit.Position = Nav != null && Nav.IsLoaded ? SettleOnNav(obsSafe) : obsSafe;
                unit.Knockback = null;
                SettleUnit(unit);
                if (sourceAbility != null && !k.SuppressImpactCallback)
                {
                    SuppressSharedPartnerKnockbackImpact(unit, k);
                    using (BeginAbilityDamageScope(owner, k.SourceAbilityIndex))
                        sourceAbility.OnKnockbackWallHit(this, owner, unit);
                }
                return;
            }
            else if (Vector2.DistanceSquared(prevPos, desired) > 1e-6f && Nav != null && Nav.IsLoaded && !Nav.TraceDashSegment(prevPos, desired, out var safe))
            {
                // Allow a unit pushed from a curb/sidewalk edge cell to exit into open traversable arena space smoothly.
                bool exitingEdge = !Nav.IsDashTraversablePoint(prevPos.X, prevPos.Y)
                    && Nav.IsDashTraversablePoint(desired.X, desired.Y);
                if (!exitingEdge)
                {
                    var clampedPos = SettleOnNav(safe);
                    if (k.Height > 0f && sourceAbility != null && sourceAbility.PreservesAirArcOnWallHit)
                    {
                        unit.Position = clampedPos;
                        k.Start = clampedPos;
                        k.End = clampedPos;
                        desired = clampedPos;
                    }
                    else
                    {
                        unit.Position = clampedPos;
                        unit.Knockback = null;
                        SettleUnit(unit);
                        if (sourceAbility != null && !k.SuppressImpactCallback)
                        {
                            SuppressSharedPartnerKnockbackImpact(unit, k);
                            using (BeginAbilityDamageScope(owner, k.SourceAbilityIndex))
                                sourceAbility.OnKnockbackWallHit(this, owner, unit);
                        }
                        return;
                    }
                }
            }
            if (sourceAbility != null && sourceAbility.CollidesKnockbackWithUnits && Vector2.DistanceSquared(prevPos, desired) > 1e-4f)
            {
                var moveDelta = desired - prevPos;
                var unitPartner = GetSharedHealthPartner(unit);
                Unit collidedUnit = null;
                float bestDist = float.MaxValue;
                for (int i = 0; i < units.Count; i++)
                {
                    var other = units[i];
                    if (other == unit || other == unitPartner || !owner.IsSkillOpponent(other)) continue;
                    if (!other.IsTargetable || other.Kind == UnitKind.Ward || other.IsComboProtected || other.IsProtected) continue;
                    // Units already riding together in the same sweeping bowling knockback (or their shared-health partner) do not re-collide.
                    if (k.SweepEnemies && other.Knockback is KnockbackState okb && okb.ClockOwnerId == k.ClockOwnerId && okb.SweepEnemies) continue;
                    if (k.SweepEnemies && GetSharedHealthPartner(other) is Unit otherPartner
                        && otherPartner.Knockback is KnockbackState pkb && pkb.ClockOwnerId == k.ClockOwnerId && pkb.SweepEnemies)
                        continue;
                    var toOther = other.Position - prevPos;
                    // Only collide with targets ahead along knockback direction (never units standing behind prevPos).
                    if (Vector2.Dot(toOther, moveDelta) <= 0f) continue;
                    float d = DistanceToSegment(other.Position, prevPos, desired);
                    if (d <= unit.HullRadius + other.HullRadius + 22f)
                    {
                        float along = toOther.LengthSquared();
                        if (along < bestDist) { bestDist = along; collidedUnit = other; }
                    }
                }
                if (collidedUnit != null)
                {
                    if (k.SweepEnemies)
                    {
                        unit.Position = desired;
                        var carryDir = SafeDirection(k.Start, k.End, SafeForward(owner), out _);
                        float remDist = Math.Max(90f, Vector2.Distance(desired, k.End));
                        float remDur = Math.Max(TickDt * 2f, k.Duration - k.Elapsed);
                        float sweepHeight = k.Height;
                        using (BeginAbilityDamageScope(owner, k.SourceAbilityIndex))
                            sourceAbility.OnKnockbackUnitHit(this, owner, unit, collidedUnit);
                        if (collidedUnit.IsAlive && !collidedUnit.IsAnchored && CanAffect(owner, collidedUnit, isDirect: true))
                        {
                            ApplyKnockback(collidedUnit, owner, carryDir, remDist, remDur,
                                height: Math.Min(sweepHeight, 75f), isDirect: true, source: sourceAbility, sweepEnemies: true);
                        }
                    }
                    else
                    {
                        unit.Position = Nav != null && Nav.IsLoaded ? SettleOnNav(desired) : desired;
                        unit.Knockback = null;
                        SettleUnit(unit);
                        using (BeginAbilityDamageScope(owner, k.SourceAbilityIndex))
                            sourceAbility.OnKnockbackUnitHit(this, owner, unit, collidedUnit);
                        return;
                    }
                }
                if (TryFindKnockbackPropHit(prevPos, desired, out int hitPropId, out _))
                {
                    unit.Position = Nav != null && Nav.IsLoaded ? SettleOnNav(desired) : desired;
                    unit.Knockback = null;
                    SettleUnit(unit);
                    if (!k.SuppressImpactCallback)
                    {
                        SuppressSharedPartnerKnockbackImpact(unit, k);
                        using (BeginAbilityDamageScope(owner, k.SourceAbilityIndex))
                            sourceAbility.OnKnockbackPropHit(this, owner, unit, hitPropId);
                    }
                    return;
                }
            }
            unit.Position = desired;
            if (progress >= 1f - Epsilon)
            {
                unit.Knockback = null;
                if (Nav != null && Nav.IsLoaded)
                    unit.Position = k.PassThroughTerrain
                        ? SettleOnNav(unit.Position, k.StartZone, k.StartComponent)
                        : SettleOnNav(unit.Position);
                SettleUnit(unit);
            }
        }

        void SuppressSharedPartnerKnockbackImpact(Unit unit, KnockbackState k)
        {
            if (GetSharedHealthPartner(unit) is Unit partner
                && partner.Knockback is KnockbackState pkb
                && pkb.ClockOwnerId == k.ClockOwnerId
                && pkb.SourceAbilityIndex == k.SourceAbilityIndex)
            {
                pkb.SuppressImpactCallback = true;
            }
        }

        internal static bool IgnoresActiveStun(Unit unit)
        {
            if (unit == null || HasUndispellableStun(unit)) return false;
            if (unit.Casting != null && unit.Casting.IgnoresStunDuringCast(unit))
                return true;
            if (unit.Dash != null && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.abilities.Count
                && unit.abilities[unit.Dash.AbilityIndex].IgnoresStunDuringDash(unit, unit.Dash))
                return true;
            if (unit.hasIgnoresStunActiveAbility)
            {
                for (int i = 0; i < unit.abilities.Count; i++) if (unit.abilities[i].IgnoresStunDuringActive(unit)) return true;
            }
            return false;
        }

        public static bool IsEffectivelyStunned(Unit unit) =>
            unit != null && unit.IsStunned && !IgnoresActiveStun(unit);

        internal static bool CanAct(Unit unit) => !IsEffectivelyStunned(unit) && IsFree(unit);

        internal static bool IsMoveableCast(Unit unit) =>
            unit != null && unit.Casting != null && unit.Casting.AllowsMovementDuringCastFor(unit);

        internal static bool CanMoveOrInteract(Unit unit) =>
            unit != null && (CanAct(unit)
                || (unit.IsAlive && !IsEffectivelyStunned(unit) && unit.Dash == null && unit.LockRemaining <= 0f
                    && !unit.HasActionBlocker && IsMoveableCast(unit)));

        public static bool CanUnitAct(Unit unit) => unit != null && CanAct(unit);

        public bool IsSlotVisible(Unit unit, int abilityIndex)
        {
            if (unit == null || abilityIndex < 0 || abilityIndex >= unit.abilities.Count) return false;
            if (unit.abilities[abilityIndex].IsHiddenSlot(this, unit)) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].HidesOtherSlots(unit, abilityIndex)) return false;
            return true;
        }

        public bool HidesHud(Unit unit)
        {
            if (unit == null) return false;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].HidesHud(unit)) return true;
            return false;
        }

        public int QueuedCountForSlot(Unit unit, int abilityIndex)
        {
            if (unit == null || abilityIndex < 0) return 0;
            int total = 0;
            for (int i = 0; i < unit.bufferedOrders.Count; i++)
                if (unit.bufferedOrders[i].Kind == OrderKind.Cast && unit.bufferedOrders[i].AbilityIndex == abilityIndex) total++;
            for (int i = 0; i < unit.abilities.Count; i++)
                total += unit.abilities[i].QueuedOrderCount(unit, abilityIndex);
            return total;
        }

        /// <summary>Returns the unit owning the shared HP and barrier pool (direct combat owner when <see cref="Unit.SharesOwnerHealth"/> is true, otherwise <paramref name="unit"/>).</summary>
        public Unit HealthPoolUnit(Unit unit)
        {
            if (unit != null && unit.SharesOwnerHealth)
            {
                var cur = GetUnit(unit.OwnerUnitId);
                int guard = 0;
                while (cur != null && guard++ < 8)
                {
                    if (cur.IsHeroCombatant || (cur.Kind == UnitKind.Decoy && Loadouts.HeroKey(cur.Loadout) != null))
                        return cur;
                    cur = GetUnit(cur.OwnerUnitId);
                }
                var owner = GetHero(unit);
                if (owner != null) return owner;
            }
            return unit;
        }

        public bool TryGetResourceBar(Unit unit, out ResourceBarState state, bool isOwnerViewer = true)
        {
            state = default;
            if (unit == null) return false;
            for (int i = unit.abilities.Count - 1; i >= 0; i--)
                if (unit.abilities[i].TryGetResourceBar(unit, out state, isOwnerViewer)) return true;
            if (unit.SharesOwnerHealth)
            {
                var owner = HealthPoolUnit(unit);
                if (owner != null && owner != unit)
                    return TryGetResourceBar(owner, out state, isOwnerViewer);
            }
            return false;
        }


        // Death and bulk resets remove modifiers without calling their dispel hooks.
        static void RestoreInventoryOrder(Unit unit)
        {
            foreach (var m in unit.modifiers)
                if (m is ITemporaryInventoryOrder order)
                {
                    order.Restore(unit);
                    return;
                }
        }

        public void RestoreTrainingUnits()
        {
            if (!IsAuthority) return;
            projectiles.Clear();
            ResetMapProps();
            Dummy.ResetCombo();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Master) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    u.abilities[a].CancelActive(this, u);
            }
            foreach (var u in units)
            {
                if (u.Loadout == null) continue;
                RestoreInventoryOrder(u);
                u.modifiers.Clear();
                u.Casting = null;
                u.MoveTarget = null;
                u.Dash = null;
                u.Knockback = null;
                u.LastHostileForcedMoveTick = -1;
                u.AllyInterceptBlockTick = -1;
                u.LockRemaining = 0f;
                u.BaseTimeScale = 1f;
                u.ClearAllChannelMultipliers();
                u.ClearBufferedOrders();
                u.ClearPendingItem();
                u.ClearPendingCast();
                u.LastDamagedTick = -1;
                if (u.Kind == UnitKind.Summon || u.Kind == UnitKind.Decoy || u.Kind == UnitKind.Ward || u.Kind == UnitKind.Objective)
                {
                    u.Health = 0f;
                    foreach (var a in u.abilities) { a.CooldownRemaining = 0f; a.ResetSnapshotState(); }
                    continue;
                }
                u.AttackWardId = -1;
                u.WardAttackCooldown = 0f;
                u.AttackSwingRemaining = 0f;
                u.LastAttackTick = -1;
                u.RoundRevivePending = false;
                u.Health = u.MaxHealth;
                if (u.Kind == UnitKind.Hero && Nav != null && Nav.IsLoaded)
                {
                    byte zone = Nav.ZoneId(u.Position.X, u.Position.Y);
                    if (zone == MapNavGrid.ZoneSnow || zone == MapNavGrid.ZoneMansion || zone == MapNavGrid.ZoneVoid)
                    {
                        var fallback = Rounds.Enabled ? Rounds.SpawnOf(u.Team) : Vector2.Zero;
                        MasterCore.SnapUnit(this, u, FindClearSpace(u, Nav.NearestFree(fallback, MapNavGrid.ZoneArena)));
                    }
                }
                if (u.Kind == UnitKind.Master)
                {
                    var hold = MasterCoreAbility.Of(u)?.HoldingPosition ?? u.Position;
                    u.MasterState = MasterState.Parked;
                    u.MasterIsLenCat = false;
                    u.MasterCastFacingLocked = false;
                    u.MasterMana = u.MasterMaxMana;
                    foreach (var a in u.abilities)
                    {
                        a.CooldownRemaining = a is ManaRestoreAbility ? a.Cooldown : 0f;
                        a.ResetSnapshotState();
                    }
                    if (MasterCoreAbility.Of(u) is MasterCoreAbility core) core.HoldingPosition = hold;
                    MasterCore.SnapUnit(this, u, hold);
                    continue;
                }
                foreach (var a in u.abilities)
                {
                    a.CooldownRemaining = 0f;
                    a.ResetSnapshotState();
                    a.OnRoundReset(this, u);
                    if (a is IChargeAbility charged) charged.RefillCharges(u);
                }
                ResetOncePerRound(u);
                for (int s = 0; s < u.inventory.Length; s++)
                    if (!u.inventory[s].IsEmpty) u.inventory[s].CooldownRemaining = 0f;
                u.ClearItemCooldowns();
            }
            for (int i = 0; i < units.Count; i++)
                if (units[i].Kind == UnitKind.Master)
                {
                    ShiroEvolution.Sync(this, units[i]);
                    LenPassive.Sync(this, units[i]);
                }
            SyncTimeScales();
        }

        internal static bool IsFinite(Vector2 v) =>
            !float.IsNaN(v.X) && !float.IsInfinity(v.X) && !float.IsNaN(v.Y) && !float.IsInfinity(v.Y);

        /// <summary>Sandbox/F10 helper: immediately kills any live unit (or downs a Master), bypassing shields, revives, and dummy infinite HP.</summary>
        public bool KillTrainingUnit(Unit unit)
        {
            if (!IsAuthority || unit == null) return false;
            if (unit.Kind == UnitKind.Master)
            {
                if (unit.MasterState == MasterState.Downed) return false;
                MasterCore.DownMaster(this, unit);
                return true;
            }
            if (!unit.IsAlive) return false;
            ForceKill(unit, preventRevive: true);
            return true;
        }

        internal void ForceKill(Unit unit, bool preventRevive = false)
        {
            if (!IsAuthority || unit == null || !unit.IsAlive) return;
            if (preventRevive)
            {
                for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                    if (unit.modifiers[i] is DanteClockModifier)
                        unit.modifiers.RemoveAt(i);
                for (int i = 0; i < unit.abilities.Count; i++)
                    unit.abilities[i].OnPreventRevive(this, unit);
                unit.RoundRevivePending = false;
            }
            unit.Health = 0f;
            SyncSharedCompanionHealth(unit);
            Kill(unit);
        }

        /// <summary>
        /// Guaranteed execution bypassing invulnerability, lethal-damage guards, barriers, and revives
        /// (also cancels pending revives if the target died earlier on the same tick).
        /// </summary>
        internal void ExecuteGuaranteedKill(Unit caster, Unit target, int abilityIndex)
        {
            if (!IsAuthority || target == null || target.Kind != UnitKind.Hero) return;
            if (target.IsAlive)
            {
                var killerHero = caster == null ? null : (caster.Kind == UnitKind.Hero ? caster : GetHero(caster));
                bool credited = killerHero != null && AreHostile(killerHero, target);
                if (credited)
                {
                    target.LastDamageSourceHeroId = killerHero.Id;
                    target.LastDamageAbilityCode = abilityIndex;
                    if (target.Health > 0f)
                        target.RecordIncomingDamage(killerHero.Id, DeathRecapSourceKind.HeroAbility,
                            (short)Math.Clamp(abilityIndex, short.MinValue, short.MaxValue),
                            DeathRecapDamageType.Pure, target.Health, 0f, Tick);
                }
                ForceKill(target, preventRevive: true);
                if (credited) NotifyKillListeners(killerHero, target, abilityIndex);
            }
            else if (target.RoundRevivePending)
            {
                for (int i = target.modifiers.Count - 1; i >= 0; i--)
                    if (target.modifiers[i] is DanteClockModifier)
                        target.modifiers.RemoveAt(i);
                for (int i = 0; i < target.abilities.Count; i++)
                    target.abilities[i].OnPreventRevive(this, target);
                target.RoundRevivePending = false;
                NotifyRoundHeroKilled(target);
            }
        }

        void Kill(Unit unit)
        {
            if (unit.Casting != null) CancelCast(unit, startCooldown: true);
            for (int i = 0; i < unit.abilities.Count; i++)
            {
                using (BeginAbilityDamageScope(unit, i))
                    unit.abilities[i].OnOwnerKilled(this, unit);
            }
            DisplaceUnit(unit);
            for (int i = 0; i < projectiles.Count; )
            {
                var p = projectiles[i];
                if (p.SourceId == unit.Id && p.Params.DieWithSource)
                {
                    projectiles.RemoveAt(i);
                    NotifyProjectileFinish(p, ProjectileEnd.SourceLost);
                    QueueProjectilePoolReturn(p);
                }
                else i++;
            }
            RestoreInventoryOrder(unit);
            for (int i = unit.modifiers.Count - 1; i >= 0; i--)
                if (!unit.modifiers[i].SurvivesDeath) unit.modifiers.RemoveAt(i);
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            unit.Casting = null;
            unit.MoveTarget = null;
            unit.Dash = null;
            unit.Knockback = null;
            unit.LockRemaining = 0f;
            unit.ClearBufferedOrders();
            unit.ClearPendingItem();
            unit.ClearPendingCast();
            TryTriggerDeathItems(unit);
            SyncTimeScales();
            if (IsRoundHero(unit))
            {
                var rawKiller = GetUnit(unit.LastDamageSourceHeroId);
                var killer = rawKiller != null && IsRoundHero(rawKiller) && AreHostile(rawKiller, unit) ? rawKiller : null;
                unit.FreezeDeathRecap(killer != null ? killer.Id : -1, Tick, clearRollingLog: !Rounds.Enabled);
                RecordHeroKillStats(unit, killer);
                EmitEvent(unit.Id, SimEventKind.HeroKilled, killer != null ? unit.LastDamageAbilityCode : -1,
                    secondaryId: killer != null ? killer.Id : -1);
                unit.LastDamageSourceHeroId = -1;
                unit.LastDamageAbilityCode = -1;
            }
            else if (unit.Kind == UnitKind.Hero)
            {
                unit.FreezeDeathRecap(unit.LastDamageSourceHeroId, Tick, clearRollingLog: true);
            }
            NotifyRoundHeroKilled(unit);
        }

        internal void ResetUnitTransientEventsAndProjectiles(Unit u)
        {
            if (u == null) return;
            u.LastCastAbility = -1;
            u.LastCastTick = -1;
            u.CastSeq = 0;
            u.LastExecuteAbility = -1;
            u.LastExecuteTick = -1;
            u.ExecuteSeq = 0;
            u.LastDashAbility = -1;
            u.LastDashEnd = default;
            u.LastDashEndTick = -1;
            u.DashEndSeq = 0;
            u.LastParriedTick = -1;
            u.LastBlinkTick = -1;
            u.LastBlinkFrom = default;
            u.LastTeleportTick = -1;
            u.LastDamagedTick = -1;
            u.LastAttackTick = -1;
            u.PressLag = 0;
            for (int i = 0; i < u.abilities.Count; i++)
            {
                u.abilities[i].LastCastTick = -1;
                u.abilities[i].LastCastTargetId = -1;
            }
            int id = u.Id;
            for (int i = events.Count - 1; i >= 0; i--)
                if (events[i].UnitId == id) events.RemoveAt(i);
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var p = projectiles[i];
                if (p.SourceId == id)
                {
                    projectiles.RemoveAt(i);
                    QueueProjectilePoolReturn(p);
                }
            }
        }
    }

    public enum DefenseResult : byte { NoDefense, Blocked, Parried, Pierced }
}
