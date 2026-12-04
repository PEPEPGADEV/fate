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
            float maxHp = isSentry ? 1f : 2f;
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
            hero != null && target != null && target != hero && target.IsAlive && target.Team != hero.Team
            && (target.Kind == UnitKind.Ward || (target.IsTargetable && !target.IsProtected && !target.IsComboProtected));

        Unit FindAttackMoveTarget(Unit hero, Vector2 point)
        {
            if (hero == null || hero.IsDisarmed) return null;
            Unit best = null;
            float bestDistSq = HeroAttackAcquireRange * HeroAttackAcquireRange;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!IsValidAttackTarget(hero, u) || !IsVisibleToTeam(u, hero.Team)) continue;
                var seen = SeenPosition(hero, u);
                float dPoint = Vector2.DistanceSquared(seen, point);
                float dSelf = Vector2.DistanceSquared(seen, hero.Position);
                if (dPoint > bestDistSq && dSelf > WardAttackRange * WardAttackRange) continue;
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
                if (HasLenOrderCancel(hero) && hero.Casting != null && !hero.Casting.IsCombo && !hero.IsStunned)
                {
                    hero.ClearBufferedOrders();
                    CancelCast(hero, startCooldown: false);
                }
                else if (hero.Casting != null && hero.Casting.CancelsOnMoveOrOtherCast)
                {
                    hero.ClearBufferedOrders();
                    CancelCast(hero, startCooldown: true);
                }
            }
            if (!CanAct(hero)) return false;
            hero.ClearPendingItem();
            hero.ClearPendingCast();

            if (hero.AttackWardId == target.Id && hero.AttackSwingRemaining > 0f)
                return true;

            hero.AttackWardId = target.Id;
            hero.AttackSwingRemaining = 0f;
            var seen = SeenPosition(hero, target);
            if (Vector2.DistanceSquared(hero.Position, seen) <= WardAttackRange * WardAttackRange)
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
            if (hero.AttackSwingRemaining > 0f)
            {
                hero.MoveTarget = null;
                Face(hero, seen - hero.Position, instant: false);
                hero.AttackSwingRemaining = Math.Max(0f, hero.AttackSwingRemaining - dt);
                if (hero.AttackSwingRemaining <= Epsilon)
                {
                    hero.AttackSwingRemaining = 0f;
                    float landRange = WardAttackRange + 60f;
                    if (Vector2.DistanceSquared(hero.Position, seen) <= landRange * landRange)
                        LandHeroAttack(hero, target);
                }
                return true;
            }
            if (Vector2.DistanceSquared(hero.Position, seen) <= WardAttackRange * WardAttackRange)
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
            if (target.Kind == UnitKind.Ward)
            {
                TryStrikeWard(hero, target);
                return;
            }
            hero.AttackSwingRemaining = HeroAttackPoint;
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

        void TryStrikeWard(Unit hero, Unit ward)
        {
            if (hero.IsDisarmed)
            {
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                return;
            }
            if (hero.WardAttackCooldown > 0f) return;
            hero.WardAttackCooldown = WardAttackInterval;
            hero.LastAttackTick = Tick;
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
            if (!IsAuthority) return;
            ward.Health = Math.Max(0f, ward.Health - 1f);
            ItemId wardItem = ward.Loadout == Loadouts.WardSentry ? ItemId.WardSentry : ItemId.WardObserver;
            EmitEvent(ward.Id, SimEventKind.ItemEffect, (int)wardItem, position: ward.Position);
            if (!ward.IsAlive)
            {
                ward.modifiers.Clear();
                hero.AttackWardId = -1;
            }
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
            switch (ItemCatalog.TargetKindOf(id))
            {
                case ItemTargetKind.UnitEnemy:
                {
                    var target = GetUnit(targetUnitId);
                    if (!CanHitEnemy(hero, target, isDirect: true) || !IsVisibleToTeam(target, hero.Team))
                        return false;
                    float range = ItemCatalog.CastRange(id);
                    var seen = SeenPosition(hero, target);
                    if (range > 0f && Vector2.DistanceSquared(hero.Position, seen) > range * range)
                    {
                        outOfRange = true;
                        return true;
                    }
                    if (TryDirection(hero.Position, seen, out dir, out _))
                        needsTurn = Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
                    return true;
                }
                case ItemTargetKind.Point:
                {
                    if (TryDirection(hero.Position, point, out dir, out _))
                        needsTurn = Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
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
            var master = GetMaster(hero);
            bool upgradedIlya = master?.Loadout == Loadouts.Ilyasviel && master.MasterUpgraded;
            ExecuteNonImmediateItem(hero, slot, id, point, targetId, upgradedIlya);
            return true;
        }
    }
}
