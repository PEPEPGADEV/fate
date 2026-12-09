using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        // ── Wards & Melee Ward Attacks (items/wards.lua) ─────────────────────

        void ExecutePlantWard(Unit hero, int slot, ItemId id, Vector2 point)
        {
            bool isSentry = id == ItemId.WardSentry;
            float range = ItemCatalog.CastRange(id);
            var pos = MasterCore.ClampTeleportLocation(hero, point, range);
            if (Nav != null && Nav.IsLoaded) pos = Nav.NearestFree(pos, MapNavGrid.ZoneArena);

            ConsumeItemCharge(hero, slot, id, 0f);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)id);
            if (!IsAuthority) return;

            string loadout = isSentry ? Loadouts.WardSentry : Loadouts.WardObserver;
            float maxHp = isSentry ? 2f : 3f;
            float lifetime = isSentry ? ItemCatalog.WardSentryLifetime : ItemCatalog.WardObserverLifetime;
            float trueSight = isSentry ? ItemCatalog.WardSentryTrueSightRange : 0f;

            var ward = SpawnOrReuseWard(hero, loadout, pos, maxHp);
            ward.modifiers.Add(new WardModifier
            {
                Parent = ward,
                Caster = hero,
                Remaining = lifetime,
                TotalDuration = lifetime,
                TrueSightRadius = trueSight,
            });
        }

        Unit SpawnOrReuseWard(Unit ownerHero, string loadout, Vector2 pos, float maxHp)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Ward && !u.IsAlive && u.Team == ownerHero.Team)
                {
                    u.OwnerUnitId = ownerHero.Id;
                    u.SetLoadout(loadout);
                    u.MaxHealth = maxHp;
                    u.Health = maxHp;
                    u.BaseTimeScale = 1f;
                    u.Position = pos;
                    for (int h = 0; h < u.history.Length; h++) u.history[h] = pos;
                    u.modifiers.Clear();
                    ResetUnitTransientEventsAndProjectiles(u);
                    u.LastTeleportTick = Tick;
                    return u;
                }
            }
            var spawned = Spawn(ownerHero.Team, pos, maxHp, 0f, loadout);
            spawned.Kind = UnitKind.Ward;
            spawned.OwnerUnitId = ownerHero.Id;
            spawned.LastTeleportTick = Tick;
            return spawned;
        }

        internal bool IsValidAttackTarget(Unit hero, Unit target) =>
            hero != null && target != null && target != hero && target.IsAlive && target.Team != hero.Team && !IsCamouflagedFrom(target, hero.Team)
            && (target.Kind == UnitKind.Ward || (target.IsTargetable && !target.IsProtected && !target.IsComboProtected));

        static IRangedBasicAttackAbility FindRangedBasicAttack(Unit hero)
        {
            if (hero == null) return null;
            for (int i = 0; i < hero.abilities.Count; i++)
                if (hero.abilities[i] is IRangedBasicAttackAbility r) return r;
            return null;
        }

        static float EffectiveAttackRange(Unit hero) =>
            FindRangedBasicAttack(hero) is IRangedBasicAttackAbility r ? r.BasicAttackRange(hero) : WardAttackRange;

        Unit FindAttackMoveTarget(Unit hero, Vector2 point)
        {
            if (hero == null || hero.IsDisarmed) return null;
            Unit best = null;
            float attackRange = EffectiveAttackRange(hero);
            float acquireRange = Math.Max(HeroAttackAcquireRange, attackRange);
            float bestDistSq = acquireRange * acquireRange;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidAttackTarget(hero, u) || !IsVisibleToTeam(u, hero.Team)) continue;
                var seen = SeenPosition(hero, u);
                float dPoint = Vector2.DistanceSquared(seen, point);
                float dSelf = Vector2.DistanceSquared(seen, hero.Position);
                if (dPoint > bestDistSq && dSelf > attackRange * attackRange) continue;
                float score = Math.Min(dPoint, dSelf);
                if (score < bestDistSq)
                {
                    bestDistSq = score;
                    best = u;
                }
            }
            return best;
        }

        bool IssueAttackTarget(Unit hero, Unit target, bool allowCancel = true)
        {
            if (Paused || Rounds.InBuyPhase || hero == null) return false;
            if (hero.IsDisarmed)
            {
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                return false;
            }
            if (!IsValidAttackTarget(hero, target) || !IsVisibleToTeam(target, hero.Team))
                return false;
            if (allowCancel)
            {
                CancelDashOnOrder(hero);
                if (HasLenOrderCancel(hero) && hero.Casting != null && !hero.Casting.IsCombo && !hero.IsStunned
                    && !hero.Casting.IgnoresStunDuringCast(hero))
                {
                    hero.ClearBufferedOrders();
                    CancelCast(hero, startCooldown: false);
                }
                else if (hero.Casting != null && hero.Casting.CancelsOnMoveOrOtherCastFor(hero))
                {
                    hero.ClearBufferedOrders();
                    CancelCast(hero, startCooldown: true);
                }
            }
            if (!CanAct(hero)) return false;
            if (TryStartAbilityShadow(hero, target)) return true;
            CancelAbilityShadow(hero);
            hero.ClearPendingItem();
            hero.ClearPendingCast();

            if (hero.AttackWardId == target.Id && hero.AttackSwingRemaining > 0f)
                return true;

            hero.AttackWardId = target.Id;
            hero.AttackSwingRemaining = 0f;
            var seen = SeenPosition(hero, target);
            float attackRange = EffectiveAttackRange(hero);
            if (Vector2.DistanceSquared(hero.Position, seen) <= attackRange * attackRange)
            {
                hero.MoveTarget = null;
                Face(hero, seen - hero.Position, instant: false);
                TryBeginOrStrikeTarget(hero, target);
                return true;
            }
            if (IssueMove(hero, target.Position, allowCancel))
            {
                hero.AttackWardId = target.Id;
                return true;
            }
            return false;
        }

        bool StepWardAttack(Unit hero, float dt)
        {
            var target = GetUnit(hero.AttackWardId);
            if (hero.IsDisarmed || !IsValidAttackTarget(hero, target) || !IsVisibleToTeam(target, hero.Team))
            {
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                return false;
            }
            var seen = SeenPosition(hero, target);
            float attackRange = EffectiveAttackRange(hero);
            if (hero.AttackSwingRemaining > 0f)
            {
                hero.MoveTarget = null;
                Face(hero, seen - hero.Position, instant: false);
                hero.AttackSwingRemaining = Math.Max(0f, hero.AttackSwingRemaining - dt);
                if (hero.AttackSwingRemaining <= Epsilon)
                {
                    hero.AttackSwingRemaining = 0f;
                    float landRange = attackRange + 60f;
                    if (Vector2.DistanceSquared(hero.Position, seen) <= landRange * landRange)
                        LandHeroAttack(hero, target);
                }
                return true;
            }
            if (Vector2.DistanceSquared(hero.Position, seen) <= attackRange * attackRange)
            {
                hero.MoveTarget = null;
                Face(hero, seen - hero.Position, instant: false);
                TryBeginOrStrikeTarget(hero, target);
                return true;
            }
            var finalGoal = hero.moveWaypoints.Count > 0
                ? hero.moveWaypoints[hero.moveWaypoints.Count - 1]
                : (hero.MoveTarget ?? hero.Position);
            if (!hero.MoveTarget.HasValue || Vector2.DistanceSquared(finalGoal, target.Position) > 48f * 48f)
            {
                if (IssueMove(hero, target.Position) && hero.MoveTarget.HasValue)
                    hero.AttackWardId = target.Id;
                else
                    hero.AttackWardId = -1;
            }
            return false;
        }

        void TryBeginOrStrikeTarget(Unit hero, Unit target)
        {
            if (hero.IsDisarmed)
            {
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                return;
            }
            if (hero.WardAttackCooldown > 0f) return;
            var ranged = FindRangedBasicAttack(hero);
            hero.AttackSwingRemaining = ranged != null ? ranged.BasicAttackPoint(hero) : HeroAttackPoint;
            hero.LastAttackTick = Tick;
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
        }

        void LandHeroAttack(Unit hero, Unit target)
        {
            if (hero.IsDisarmed)
            {
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                return;
            }
            var ranged = FindRangedBasicAttack(hero);
            if (ranged != null)
            {
                float point = ranged.BasicAttackPoint(hero);
                float interval = ranged.BasicAttackInterval(hero);
                hero.WardAttackCooldown = Math.Max(0f, interval - point);
                hero.modifiers.RemoveAll(m => m is InvisibleModifier);
                if (ranged.TryFireRangedBasicAttack(this, hero, target))
                    return;
            }
            if (target.Kind == UnitKind.Ward)
            {
                TryStrikeWard(hero, target);
                return;
            }
            hero.WardAttackCooldown = Math.Max(0f, HeroAttackInterval - HeroAttackPoint);
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
            if (!IsAuthority) return;
            var prevSource = activeDamageSource;
            activeDamageSource = DamageSourceKind.BasicAttack;
            try { ApplyDamage(hero, target, hero.Agility, isDirect: true); }
            finally { activeDamageSource = prevSource; }
            if (!target.IsAlive)
                hero.AttackWardId = -1;
        }

        internal void DamageWardHit(Unit hero, Unit ward)
        {
            if (!IsAuthority || ward == null || ward.Kind != UnitKind.Ward || !ward.IsAlive) return;
            ward.Health = Math.Max(0f, ward.Health - 1f);
            ItemId wardItem = ward.Loadout == Loadouts.WardSentry ? ItemId.WardSentry : ItemId.WardObserver;
            EmitEvent(ward.Id, SimEventKind.ItemEffect, (int)wardItem, position: ward.Position, secondaryId: ward.IsAlive ? 0 : 1);
            if (!ward.IsAlive)
            {
                ward.modifiers.Clear();
                if (hero != null && hero.AttackWardId == ward.Id) hero.AttackWardId = -1;
            }
        }

        void TryStrikeWard(Unit hero, Unit ward)
        {
            hero.WardAttackCooldown = Math.Max(0f, WardAttackInterval - HeroAttackPoint);
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
            DamageWardHit(hero, ward);
        }

        // ── Strashilka (items/strashilka.lua) ────────────────────────────────

        void ExecuteStrashilka(Unit hero, int slot, Vector2 point)
        {
            float range = ItemCatalog.CastRange(ItemId.Strashilka);
            var pos = MasterCore.ClampTeleportLocation(hero, point, range);
            if (Nav != null && Nav.IsLoaded) pos = Nav.NearestFree(pos, MapNavGrid.ZoneArena);

            ConsumeItemCharge(hero, slot, ItemId.Strashilka, 0f);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.Strashilka);
            if (!IsAuthority) return;

            var mine = SpawnOrReuseStrashilkaUnit(hero, Loadouts.StrashilkaMine, pos);
            Face(mine, new Vector2(0f, -1f), instant: true);
            StrashilkaMineAbility.Of(mine)?.Arm();
        }

        internal void SummonStrashilkaHunter(Unit ownerHero, Unit mine, Unit victim)
        {
            if (!IsAuthority || ownerHero == null || victim == null) return;
            var spawnPos = victim.Position - MasterCore.SafeForward(victim) * StrashilkaHunterAbility.SpawnBehind;
            var hunter = SpawnOrReuseStrashilkaUnit(ownerHero, Loadouts.StrashilkaHunter, spawnPos);
            StrashilkaHunterAbility.Of(hunter)?.StartHunt(this, hunter, mine, victim);
        }

        Unit SpawnOrReuseStrashilkaUnit(Unit ownerHero, string loadout, Vector2 pos)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Summon && !u.IsAlive && u.Team == ownerHero.Team && u.Loadout == loadout)
                {
                    u.OwnerUnitId = ownerHero.Id;
                    u.MaxHealth = 100f;
                    u.Health = 100f;
                    u.MoveSpeed = 0f;
                    u.BaseTimeScale = 1f;
                    u.Position = pos;
                    for (int h = 0; h < u.history.Length; h++) u.history[h] = pos;
                    u.modifiers.Clear();
                    u.Dash = null;
                    u.Knockback = null;
                    u.MoveTarget = null;
                    ResetUnitTransientEventsAndProjectiles(u);
                    u.LastTeleportTick = Tick;
                    for (int a = 0; a < u.abilities.Count; a++) u.abilities[a].ResetSnapshotState();
                    SyncTimeScales();
                    return u;
                }
            }
            var spawned = Spawn(ownerHero.Team, pos, 100f, 0f, loadout);
            spawned.Kind = UnitKind.Summon;
            spawned.OwnerUnitId = ownerHero.Id;
            spawned.LastTeleportTick = Tick;
            return spawned;
        }

        bool TryGetItemCastDirection(Unit hero, ItemId id, Vector2 point, int targetUnitId, out Vector2 dir, out bool needsTurn, out bool outOfRange)
        {
            dir = default;
            needsTurn = false;
            outOfRange = false;
            bool fp = HasFirstPersonMode(hero);
            switch (ItemCatalog.TargetKindOf(id))
            {
                case ItemTargetKind.UnitEnemy:
                {
                    var target = GetUnit(targetUnitId);
                    if (!CanHitEnemy(hero, target, isDirect: true) || IsCamouflagedFrom(target, hero.Team) || !IsVisibleToTeam(target, hero.Team))
                        return false;
                    float range = ItemCatalog.CastRange(id);
                    var seen = SeenPosition(hero, target);
                    if (range > 0f && Vector2.DistanceSquared(hero.Position, seen) > range * range)
                    {
                        outOfRange = true;
                        return true;
                    }
                    if (TryDirection(hero.Position, seen, out dir, out _))
                        needsTurn = !fp && Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
                    return true;
                }
                case ItemTargetKind.Point:
                {
                    if (id != ItemId.BlinkDagger && TryDirection(hero.Position, point, out dir, out _))
                        needsTurn = !fp && Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
                    return true;
                }
                case ItemTargetKind.NoTarget:
                    return true;
                default:
                    return false;
            }
        }

        bool StepPendingItem(Unit hero)
        {
            if (!hero.HasPendingItem) return false;
            if (hero.Kind != UnitKind.Hero || Rounds.InBuyPhase || !hero.IsAlive || hero.IsStunned
                || hero.IsSilenced || hero.IsComboProtected
                || hero.HasActionBlocker || hero.HasOrderBlockingAbility
                || VanishStepModifier.Of(hero) != null
                || hero.Casting != null || hero.Dash != null || hero.LockRemaining > 0f)
            {
                hero.ClearPendingItem();
                if (hero.Casting == null && hero.Dash == null) hero.MoveTarget = null;
                return false;
            }
            if (hero.PendingItemSlot >= ItemCatalog.MainSlotCount)
            {
                hero.ClearPendingItem();
                hero.MoveTarget = null;
                return false;
            }
            var slotItem = hero.inventory[hero.PendingItemSlot];
            if (slotItem.IsEmpty || slotItem.Id != hero.PendingItemId || !slotItem.IsReady)
            {
                hero.ClearPendingItem();
                hero.MoveTarget = null;
                return false;
            }
            if (!TryGetItemCastDirection(hero, hero.PendingItemId, hero.PendingItemPoint, hero.PendingItemTargetId,
                out var dir, out bool needsTurn, out bool outOfRange))
            {
                hero.ClearPendingItem();
                hero.MoveTarget = null;
                return false;
            }
            if (outOfRange)
            {
                if (HasFirstPersonMode(hero))
                {
                    hero.ClearPendingItem();
                    return false;
                }
                var target = GetUnit(hero.PendingItemTargetId);
                int pendingSlot = hero.PendingItemSlot;
                var pendingId = hero.PendingItemId;
                var pendingPoint = hero.PendingItemPoint;
                int pendingTargetId = hero.PendingItemTargetId;
                if (target != null && StepChaseMove(hero, target.Position))
                {
                    hero.PendingItemSlot = pendingSlot;
                    hero.PendingItemId = pendingId;
                    hero.PendingItemPoint = pendingPoint;
                    hero.PendingItemTargetId = pendingTargetId;
                }
                else
                {
                    hero.ClearPendingItem();
                    hero.MoveTarget = null;
                }
                return false;
            }
            hero.MoveTarget = null;
            if (needsTurn)
            {
                Face(hero, dir, instant: false);
                return true;
            }

            int slot = hero.PendingItemSlot;
            var id = hero.PendingItemId;
            var point = hero.PendingItemPoint;
            int targetId = hero.PendingItemTargetId;
            hero.ClearPendingItem();
            if (dir != default) Face(hero, dir, instant: false);
            ExecuteNonImmediateItem(hero, slot, id, point, targetId);
            return true;
        }

        // ── Vision & True Sight ──────────────────────────────────────────────

        public VisionProfile GetUnitVision(Unit unit)
        {
            if (unit == null || !unit.IsAlive || unit.IsHiddenByItem) return default;
            float baseRadius = unit.Kind switch
            {
                UnitKind.Hero or UnitKind.Decoy => HeroVisionRange,
                UnitKind.Master when unit.MasterState == MasterState.Active || unit.MasterState == MasterState.LenLastStand => MasterVisionRange,
                UnitKind.Summon when unit.Loadout != Loadouts.StrashilkaMine && unit.Loadout != Loadouts.StrashilkaHunter => MasterVisionRange,
                UnitKind.Ward when unit.Loadout == Loadouts.WardObserver => ObserverWardVisionRange,
                _ => 0f,
            };
            if (baseRadius <= 0f) return default;
            float visionPct = 0f, visionFlat = 0f, visionCap = -1f;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IPassiveStatsAbility ps) visionFlat += ps.VisionRadiusBonus(unit);
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                var m = unit.modifiers[i];
                visionPct += m.VisionRadiusPercent;
                visionFlat += m.VisionRadiusBonus;
                float cap = m.VisionRadiusCap;
                if (cap >= 0f && (visionCap < 0f || cap < visionCap))
                    visionCap = cap;
            }
            baseRadius = Math.Max(0f, baseRadius + visionFlat);
            if (visionPct != 0f)
                baseRadius = Math.Max(0f, baseRadius * Math.Max(0f, 1f + visionPct / 100f));
            if (visionCap >= 0f)
                baseRadius = Math.Min(baseRadius, visionCap);
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].TryModifyVision(unit, baseRadius, out var modified))
                    return visionCap >= 0f ? ClampVisionProfile(modified, visionCap) : modified;
            return VisionProfile.Circle(baseRadius);
        }

        static VisionProfile ClampVisionProfile(VisionProfile profile, float cap)
        {
            float maxR = MathF.Max(0f, cap);
            if (profile.IsDirectional)
                return VisionProfile.Directional(
                    MathF.Min(profile.Radius, maxR),
                    MathF.Min(profile.ForwardRadius, maxR),
                    profile.ForwardDir, profile.CosInner, profile.CosOuter,
                    profile.Unobstructed, profile.HideEnemyCone);
            return VisionProfile.Circle(MathF.Min(profile.Radius, maxR), profile.Unobstructed);
        }

        public bool HasModifierFogReveal(Unit target, int viewerTeam)
        {
            if (target == null || !target.IsAlive || viewerTeam < 0) return false;
            for (int i = 0; i < target.modifiers.Count; i++)
                if (target.modifiers[i].RevealsParentThroughFogToTeam(viewerTeam)) return true;
            return false;
        }

        public bool HasModifierTrueSightReveal(Unit target, int viewerTeam)
        {
            if (target == null || !target.IsAlive || viewerTeam < 0) return false;
            for (int i = 0; i < target.modifiers.Count; i++)
                if (target.modifiers[i].RevealsParentWithTrueSightToTeam(viewerTeam)) return true;
            return false;
        }

        public bool HasTeamSight(Vector2 point, int viewerTeam, bool ignoreWardsAndZone = false)
        {
            if (Nav == null || !Nav.IsLoaded) return true;
            if (!ignoreWardsAndZone && Rounds.IsCaptureZoneActive
                && Vector2.DistanceSquared(point, Rounds.ZoneCenter) <= Rounds.ZoneRadius * Rounds.ZoneRadius)
                return true;
            if (Rounds.Enabled && (viewerTeam == 0 || viewerTeam == 1)
                && Vector2.DistanceSquared(point, Rounds.SpawnOf(viewerTeam)) <= RoundState.BaseShopRadius * RoundState.BaseShopRadius)
                return true;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team != viewerTeam || u.IsHiddenByItem) continue;
                if (ignoreWardsAndZone && u.Kind == UnitKind.Ward) continue;
                var vision = GetUnitVision(u);
                if (vision.MaxRadius > 0f && vision.Contains(u.Position, point)
                    && (vision.Unobstructed || Nav.HasLineOfSight(u.Position, point)))
                    return true;
            }
            return false;
        }

        /// <summary>True if any living allied ability explicitly reveals <paramref name="target"/> with true sight (e.g. Vespa R Perfect attunement).</summary>
        public bool HasTeamTargetReveal(Unit target, int viewerTeam)
        {
            if (target == null || !target.IsAlive) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team != viewerTeam) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a].RevealsTargetWithTrueSight(u, target)) return true;
            }
            return false;
        }

        /// <summary>True if any living allied Sentry ward, vision true-sight aura (e.g. Len's cat), Dust reveal, or target reveal exposes <paramref name="target"/> to <paramref name="viewerTeam"/>.</summary>
        public bool HasTrueSight(Unit target, int viewerTeam)
        {
            if (target == null) return false;
            if (HasTeamTargetReveal(target, viewerTeam) || HasModifierTrueSightReveal(target, viewerTeam)) return true;
            bool upgradedLen = HasUpgradedLenStealth(target);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team != viewerTeam || u.IsHiddenByItem) continue;
                if (u.Kind == UnitKind.Ward)
                {
                    var wm = WardModifier.Of(u);
                    if (wm != null && wm.TrueSightRadius > 0f)
                    {
                        float tsRadius = upgradedLen ? wm.TrueSightRadius * 0.5f : wm.TrueSightRadius;
                        if (Vector2.DistanceSquared(u.Position, target.Position) <= tsRadius * tsRadius)
                            return true;
                    }
                    continue;
                }
                bool grantsTrueSight = false;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a].GrantsTrueSightInVision(u))
                    {
                        grantsTrueSight = true;
                        break;
                    }
                }
                if (!grantsTrueSight) continue;
                var vision = GetUnitVision(u);
                if (vision.MaxRadius > 0f && vision.Contains(u.Position, target.Position)
                    && (vision.Unobstructed || Nav == null || !Nav.IsLoaded || Nav.HasLineOfSight(u.Position, target.Position)))
                    return true;
            }
            return false;
        }

        /// <summary>True when <paramref name="target"/> is optically camouflaged and not exposed by True Sight for <paramref name="viewerTeam"/>.</summary>
        public bool IsCamouflagedFrom(Unit target, int viewerTeam) =>
            target != null && target.IsCamouflaged && (viewerTeam < 0 || !HasTrueSight(target, viewerTeam));

        /// <summary>True when <paramref name="target"/> ignores non-direct AoE hits from <paramref name="attackerTeam"/>.</summary>
        public bool IsDirectOnlyFrom(Unit target, int attackerTeam) =>
            target != null && (target.IsDirectOnly || IsCamouflagedFrom(target, attackerTeam));

        public bool HasTeamEnemyFogVision(int viewerTeam)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.IsAlive && u.Team == viewerTeam && u.GrantsEnemyFogVision)
                    return true;
            }
            return false;
        }

        public bool IsVisibleToTeam(Unit target, int viewerTeam)
        {
            if (target == null || !target.IsAlive || target.IsHiddenByItem) return false;
            if (target.Team == viewerTeam) return true;
            if (target.Loadout == Loadouts.StrashilkaMine && StrashilkaMineAbility.Of(target)?.Stage != StrashilkaMineStage.Opening)
                return false;
            bool selfRevealed = (target.RevealsOwnerToEnemies && !HasLenStealth(target)) || HasTeamTargetReveal(target, viewerTeam);
            bool modFogReveal = HasModifierFogReveal(target, viewerTeam);
            bool fogBypass = selfRevealed || modFogReveal || (target.Kind != UnitKind.Ward
                && !(target.Kind == UnitKind.Master && target.MasterState != MasterState.Active && target.MasterState != MasterState.LenLastStand)
                && HasTeamEnemyFogVision(viewerTeam));
            if (!fogBypass && !HasTeamSight(target.Position, viewerTeam, ignoreWardsAndZone: HasUpgradedLenStealth(target))) return false;
            return selfRevealed || !target.IsInvisible || HasTrueSight(target, viewerTeam);
        }
    }
}
