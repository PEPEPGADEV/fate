using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        // ── Wards & Melee Ward Attacks (items/wards.lua) ─────────────────────

        void ExecutePlantWard(Unit hero, int slot, ItemId id, Vector2 point, Vector2? originOverride = null)
        {
            bool isSentry = id == ItemId.WardSentry;
            float range = ItemCatalog.CastRange(id);
            var origin = originOverride ?? hero.Position;
            var pos = ClampPointInRange(origin, point, MasterCore.SafeForward(hero), range);
            pos = ResolveNearestInCurrentZone(origin, pos);

            ConsumeItemCharge(hero, slot, id, 0f);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)id, position: pos);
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
                    u.modifiers.Clear();
                    ResetUnitTransientEventsAndProjectiles(u);
                    u.SnapPosition(pos, Tick);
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
            hero != null && target != null && target != hero && target.IsAlive && hero.IsSkillOpponent(target) && !IsCamouflagedFrom(target, hero)
            && !IsHarmPrevented(hero, target)
            && (target.Kind == UnitKind.Ward || (target.IsTargetable && !target.IsProtected && !target.IsComboProtected));

        static IRangedBasicAttackAbility FindRangedBasicAttack(Unit hero)
        {
            if (hero == null) return null;
            for (int i = 0; i < hero.abilities.Count; i++)
                if (hero.abilities[i] is IRangedBasicAttackAbility r && r.IsRangedBasicAttackActive(hero)) return r;
            return null;
        }

        IBasicAttackProxyAbility FindBasicAttackProxy(Unit hero)
        {
            if (hero == null) return null;
            for (int i = 0; i < hero.abilities.Count; i++)
                if (hero.abilities[i] is IBasicAttackProxyAbility p && p.IsBasicAttackProxyActive(this, hero)) return p;
            return null;
        }

        float EffectiveAttackRange(Unit hero)
        {
            if (FindRangedBasicAttack(hero) is IRangedBasicAttackAbility r)
                return r.BasicAttackRange(hero);
            if (FindBasicAttackProxy(hero) is IBasicAttackProxyAbility p)
                return p.BasicAttackProxyRange(this, hero);
            return WardAttackRange;
        }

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
                if (!IsValidAttackTarget(hero, u) || !IsVisibleTo(u, hero)) continue;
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

        bool IssueAttackTarget(Unit hero, Unit target, bool allowCancel = true, bool fromAttackCommand = false)
        {
            if (Paused || Rounds.InBuyPhase || hero == null) return false;
            if (hero.IsDisarmed)
            {
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                return false;
            }
            if (!IsValidAttackTarget(hero, target) || !IsVisibleTo(target, hero))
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
            if (TryStartAbilityShadow(hero, target, fromAttackCommand)) return true;
            CancelAbilityShadow(hero);
            hero.ClearPendingItem();
            hero.ClearPendingCast();

            if (hero.AttackWardId == target.Id && hero.AttackSwingRemaining > 0f)
                return true;

            hero.AttackWardId = target.Id;
            hero.AttackSwingRemaining = 0f;
            var seen = SeenPosition(hero, target);
            if (InAttackReach(hero, target, seen))
            {
                hero.MoveTarget = null;
                Face(hero, seen - hero.Position, instant: false);
                TryBeginOrStrikeTarget(hero, target);
                return true;
            }
            if (Rounds.Duel.IsTriadFighting && hero.Kind == UnitKind.Hero && Rounds.Duel.IsDuelist(hero))
                return false;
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
            if (hero.IsDisarmed || !IsValidAttackTarget(hero, target) || !IsVisibleTo(target, hero))
            {
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
                return false;
            }
            var seen = SeenPosition(hero, target);
            float attackRange = EffectiveAttackRange(hero);
            var proxy = FindBasicAttackProxy(hero);
            if (hero.AttackSwingRemaining > 0f)
            {
                hero.MoveTarget = null;
                Unit proxyUnit = proxy?.GetBasicAttackProxyUnit(this, hero);
                if (proxy != null)
                {
                    if (!proxy.CanBasicAttackProxyAct(this, hero))
                    {
                        hero.AttackSwingRemaining = 0f;
                        if (proxyUnit != null) proxyUnit.AttackSwingRemaining = 0f;
                        return true;
                    }
                    proxy.KeepBasicAttackProxyAimed(this, hero, target);
                }
                Face(hero, seen - hero.Position, instant: false);
                var style = BasicAttackOf(hero, target);
                float before = hero.AttackSwingRemaining, after = before - dt * (style?.BasicAttackRate(hero) ?? 1f);
                hero.AttackSwingRemaining = after <= Epsilon ? 0f : after;
                if (proxyUnit != null) proxyUnit.AttackSwingRemaining = hero.AttackSwingRemaining;
                float landRange = Math.Max(attackRange, style?.BasicReach(hero, target) ?? 0f) + 60f;
                bool inRange = Vector2.DistanceSquared(hero.Position, seen) <= landRange * landRange;
                if (!inRange && proxyUnit != null)
                {
                    float standLand = WardAttackRange + 80f;
                    inRange = Vector2.DistanceSquared(proxyUnit.Position, seen) <= standLand * standLand;
                }
                if (!inRange) return true;
                float last = BasicHitAt(style, BasicHitCount(style) - 1);
                for (int hit = 0; hit < BasicHitCount(style) && hero.IsAlive && hero.AttackWardId == target.Id; hit++)
                {
                    float left = last - BasicHitAt(style, hit) + Epsilon; // the swing counts down to its last hit
                    if (!(before > left && after <= left)) continue;
                    LandHeroAttack(hero, target, style, hit);
                    proxy?.OnBasicAttackProxyLanded(this, hero, target);
                }
                return true;
            }
            if (InAttackReach(hero, target, seen))
            {
                hero.MoveTarget = null;
                Face(hero, seen - hero.Position, instant: false);
                TryBeginOrStrikeTarget(hero, target);
                return true;
            }
            if (Rounds.Duel.IsTriadFighting && hero.Kind == UnitKind.Hero && Rounds.Duel.IsDuelist(hero))
            {
                hero.AttackWardId = -1;
                return false;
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
            float attackPoint = ranged != null ? ranged.BasicAttackPoint(hero) : HeroAttackPoint;
            var proxy = FindBasicAttackProxy(hero);
            if (proxy != null)
            {
                if (!proxy.CanBasicAttackProxyAct(this, hero)) return;
                hero.AttackSwingRemaining = attackPoint;
                proxy.PrepareBasicAttackProxy(this, hero, target, attackPoint);
                hero.modifiers.RemoveAll(m => m is InvisibleModifier);
                if (proxy.GetBasicAttackProxyUnit(this, hero) is Unit proxyUnit)
                {
                    proxyUnit.AttackSwingRemaining = attackPoint;
                    proxyUnit.modifiers.RemoveAll(m => m is InvisibleModifier);
                }
                return;
            }
            var style = BasicAttackOf(hero, target);
            if (style?.TryBeginBasic(this, hero, target) == true)
            {
                hero.WardAttackCooldown = HeroAttackInterval / style.BasicAttackRate(hero);
                hero.modifiers.RemoveAll(m => m is InvisibleModifier);
                return;
            }
            hero.AttackSwingRemaining = style != null ? BasicHitAt(style, BasicHitCount(style) - 1) : attackPoint;
            hero.LastAttackTick = Tick;
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
        }

        static IBasicAttackOverride BasicAttackOf(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.abilities.Count; i++)
                    if (unit.abilities[i] is IBasicAttackOverride style) return style;
            return null;
        }

        // Wards are struck by the shared rule.
        static IBasicAttackOverride BasicAttackOf(Unit hero, Unit target) => target.Kind == UnitKind.Ward ? null : BasicAttackOf(hero);

        bool InAttackReach(Unit hero, Unit target, Vector2 seen)
        {
            float reach = BasicAttackOf(hero, target)?.BasicReach(hero, target) ?? EffectiveAttackRange(hero);
            return Vector2.DistanceSquared(hero.Position, seen) <= reach * reach;
        }

        static int BasicHitCount(IBasicAttackOverride style) => style?.BasicHitCount ?? 1;
        static float BasicHitAt(IBasicAttackOverride style, int hit) => style?.BasicHitAt(hit) ?? HeroAttackPoint;

        /// <summary>Pace of the hero's basic attack; 1 = one attack in <see cref="HeroAttackInterval"/>.</summary>
        public static float BasicAttackRate(Unit unit) => BasicAttackOf(unit)?.BasicAttackRate(unit) ?? 1f;

        void LandHeroAttack(Unit hero, Unit target, IBasicAttackOverride style, int hit)
        {
            if (hero.IsDisarmed || IsHarmPrevented(hero, target))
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
            // From the first hit on: breaking off a double attack must not give the next one early.
            hero.WardAttackCooldown = Math.Max(0f, HeroAttackInterval - BasicHitAt(style, hit)) / (style?.BasicAttackRate(hero) ?? 1f);
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
            if (!IsAuthority) return;
            using (BeginDamageSourceScope(DamageSourceKind.BasicAttack))
            {
                float dealt = ApplyDamage(hero, target, hero.Agility * (style?.BasicHitDamage(hit) ?? 1f), isDirect: true);
                style?.OnBasicHit(this, hero, target, hit, WasHitCountered(hero, target, dealt));
            }
            if (target.IsAlive) return;
            hero.AttackWardId = -1;
            hero.AttackSwingRemaining = 0f;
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

        void ExecuteStrashilka(Unit hero, int slot, Vector2 point, Vector2? originOverride = null) =>
            PlantStrashilkaMine(hero, slot, point, ItemId.Strashilka, hasSquashPayload: false, originOverride);

        void ExecuteMegaStrashilkaSquash(Unit hero, int slot, Vector2 point, Vector2? originOverride = null) =>
            PlantStrashilkaMine(hero, slot, point, ItemId.MegaStrashilkaSquash, hasSquashPayload: true, originOverride);

        void PlantStrashilkaMine(Unit hero, int slot, Vector2 point, ItemId itemId, bool hasSquashPayload, Vector2? originOverride = null)
        {
            float range = ItemCatalog.CastRange(itemId);
            var origin = originOverride ?? hero.Position;
            var pos = ClampPointInRange(origin, point, MasterCore.SafeForward(hero), range);
            pos = ResolveNearestInCurrentZone(origin, pos);

            ConsumeItemCharge(hero, slot, itemId, 0f);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)itemId, position: pos);
            if (!IsAuthority) return;

            var mine = SpawnOrReuseStrashilkaUnit(hero, Loadouts.StrashilkaMine, pos);
            Face(mine, new Vector2(0f, -1f), instant: true);
            StrashilkaMineAbility.Of(mine)?.Arm(hasSquashPayload);
        }

        // ── PvZ Squash ("Кабачок") ───────────────────────────────────────────

        void ExecutePlantSquash(Unit hero, int slot, Vector2 point, Vector2? originOverride = null)
        {
            float range = ItemCatalog.CastRange(ItemId.Squash);
            var origin = originOverride ?? hero.Position;
            var pos = ClampPointInRange(origin, point, MasterCore.SafeForward(hero), range);
            pos = ResolveNearestInCurrentZone(origin, pos);

            ConsumeItemCharge(hero, slot, ItemId.Squash, ItemCatalog.SquashCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.Squash, position: pos);
            if (!IsAuthority) return;

            var squash = SpawnOrReuseStrashilkaUnit(hero, Loadouts.Squash, pos);
            var aimDir = TryDirection(origin, pos, out var d, out _) ? d : MasterCore.SafeForward(hero);
            Face(squash, aimDir, instant: true);
            SquashAbility.Of(squash)?.Arm(squash);
        }

        void ExecutePlantBigBob(Unit hero, int slot, Vector2 point, Vector2? originOverride = null)
        {
            float range = ItemCatalog.CastRange(ItemId.BigBob);
            var origin = originOverride ?? hero.Position;
            var pos = ClampPointInRange(origin, point, MasterCore.SafeForward(hero), range);
            pos = ResolveNearestInCurrentZone(origin, pos);

            ConsumeItemCharge(hero, slot, ItemId.BigBob, ItemCatalog.BigBobCooldown);
            StartTeamItemCooldown(hero, ItemId.BigBob, ItemCatalog.BigBobCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.BigBob, position: pos);
            if (!IsAuthority) return;

            var squash = SpawnOrReuseStrashilkaUnit(hero, Loadouts.Squash, pos);
            var aimDir = TryDirection(origin, pos, out var d, out _) ? d : MasterCore.SafeForward(hero);
            Face(squash, aimDir, instant: true);
            SquashAbility.Of(squash)?.ArmBigBob(squash, pos, DuelState.BigBobIntroFallDuration, ItemCatalog.BigBobLifetime);
        }

        internal Unit SpawnHallucinationSquash(Unit victim, Vector2 pos, float lifetime)
        {
            var squash = SpawnOrReuseHallucinationSquashUnit(victim, pos);
            if (squash == null) return null;
            var aimDir = TryDirection(pos, victim.Position, out var d, out _) ? d : MasterCore.SafeForward(victim);
            Face(squash, aimDir, instant: true);
            SquashAbility.Of(squash)?.ArmHallucination(squash, victim, lifetime);
            return squash;
        }

        internal Unit SpawnHallucinationBigBob(Unit victim, Vector2 pos, float introFallDuration, float lifetime = 0f)
        {
            var squash = SpawnOrReuseHallucinationSquashUnit(victim, pos);
            if (squash == null) return null;
            var aimDir = TryDirection(pos, victim.Position, out var d, out _) ? d : MasterCore.SafeForward(victim);
            Face(squash, aimDir, instant: true);
            SquashAbility.Of(squash)?.ArmHallucinationBigBob(squash, victim, pos, introFallDuration, lifetime);
            return squash;
        }

        Unit SpawnOrReuseHallucinationSquashUnit(Unit victim, Vector2 pos)
        {
            if (!IsAuthority || victim == null || !victim.IsAlive) return null;
            int enemyTeam = victim.Team == 0 ? 1 : 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Summon && !u.IsAlive && u.Team == enemyTeam && u.Loadout == Loadouts.Squash)
                {
                    u.OwnerUnitId = -1;
                    u.MaxHealth = 100f;
                    u.Health = 100f;
                    u.MoveSpeed = 0f;
                    u.BaseTimeScale = 1f;
                    u.modifiers.Clear();
                    u.Dash = null;
                    u.Knockback = null;
                    u.MoveTarget = null;
                    ResetUnitTransientEventsAndProjectiles(u);
                    u.SnapPosition(pos, Tick);
                    for (int a = 0; a < u.abilities.Count; a++) u.abilities[a].ResetSnapshotState();
                    SyncTimeScales();
                    return u;
                }
            }
            var spawned = Spawn(enemyTeam, pos, 100f, 0f, Loadouts.Squash);
            spawned.Kind = UnitKind.Summon;
            spawned.OwnerUnitId = -1;
            spawned.LastTeleportTick = Tick;
            return spawned;
        }

        internal int CountActiveHallucinationSquashes(int victimUnitId, bool bigBobOnly = false, bool regularOnly = false)
        {
            if (victimUnitId < 0) return 0;
            int count = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Loadout != Loadouts.Squash) continue;
                var sq = SquashAbility.Of(u);
                if (sq == null || sq.PrivateTargetUnitId != victimUnitId) continue;
                if (bigBobOnly && !sq.IsBigBob) continue;
                if (regularOnly && sq.IsBigBob) continue;
                count++;
            }
            return count;
        }

        internal bool HasActiveHallucinationSquash(int victimUnitId, bool bigBobOnly = false, bool regularOnly = false) =>
            CountActiveHallucinationSquashes(victimUnitId, bigBobOnly, regularOnly) > 0;

        internal void ClearHallucinationSquashesFor(int victimUnitId, bool bigBobOnly = false, bool regularOnly = false)
        {
            if (!IsAuthority || victimUnitId < 0) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Loadout != Loadouts.Squash) continue;
                var sq = SquashAbility.Of(u);
                if (sq == null || sq.PrivateTargetUnitId != victimUnitId) continue;
                if (bigBobOnly && !sq.IsBigBob) continue;
                if (regularOnly && sq.IsBigBob) continue;
                sq.RemoveNow(u);
            }
        }

        internal void DetonateSquashImpact(Unit squash, Vector2 landPos)
        {
            if (!IsAuthority || squash == null) return;
            var ownerHero = GetHero(squash) ?? squash;
            var squashAb = SquashAbility.Of(squash);
            bool isBigBob = squashAb?.IsBigBob == true;
            bool isHallucination = squashAb?.IsPrivateHallucination == true;
            int privateTargetId = isHallucination ? squashAb.PrivateTargetUnitId : -1;
            var privTargetBefore = isHallucination ? GetUnit(privateTargetId) : null;
            bool hallucinationRevealed = !isHallucination || RevealsInvisibleStalkers(privTargetBefore);

            float directR = isBigBob ? DuelState.BigBobDirectRadius : ItemCatalog.SquashDirectRadius;
            float outerR = isBigBob ? DuelState.BigBobImpactRadius : ItemCatalog.SquashImpactRadius;
            float directDmg = isBigBob ? DuelState.BigBobDirectDamage : ItemCatalog.SquashDirectDamage;
            float splashDmg = isBigBob ? DuelState.BigBobSplashDamage : ItemCatalog.SquashDamage;
            float directStun = isBigBob ? DuelState.BigBobDirectStunDuration : ItemCatalog.SquashDirectStunDuration;
            float splashStun = isBigBob ? DuelState.BigBobSplashStunDuration : ItemCatalog.SquashStunDuration;
            float directR2 = directR * directR;
            float outerR2 = outerR * outerR;
            bool directHitAny = false;
            bool hitAny = false;

            bool fromChest = squashAb?.LaunchedFromChest == true;
            var damageItem = isBigBob ? (Rounds.Duel.IsActive ? ItemId.DuelBigBob : ItemId.BigBob) : fromChest ? ItemId.MegaStrashilkaSquash : ItemId.Squash;
            using (BeginItemDamageScope(damageItem))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (isHallucination && u.Id != privateTargetId) continue;
                    if (u.Kind == UnitKind.Ward || !CanHitEnemy(squash, u, isDirect: false)) continue;
                    if (isHallucination && (u.IsComboProtected || u.IsComboAnchored || u.IsProtected || u.IsHiddenFromMap))
                        continue;
                    float d2 = Vector2.DistanceSquared(u.Position, landPos);
                    if (d2 > outerR2) continue;

                    bool direct = d2 <= directR2;
                    float dmg = direct ? directDmg : splashDmg;
                    float stun = direct ? directStun : splashStun;

                    hitAny = true;
                    if (direct) directHitAny = true;
                    ApplyMagicalDamage(ownerHero, u, dmg);
                    if (stun > 0f && u.IsAlive && u.IsTargetable
                        && (!isHallucination || (!IgnoresActiveStun(u) && (u.Casting == null || !u.Casting.IsComboFor(u)))))
                    {
                        if (direct)
                        {
                            var flat = ApplyModifier<SquashFlattenedModifier>(u, ownerHero, stun);
                            if (flat != null) flat.TotalDuration = stun;
                        }
                        else
                        {
                            ApplyModifier<StunModifier>(u, ownerHero, stun);
                        }
                    }
                }
            }

            if (isHallucination && GetUnit(privateTargetId) is Unit privTarget && privTarget.IsAlive)
            {
                for (int a = 0; a < privTarget.abilities.Count; a++)
                    if (privTarget.abilities[a] is ILocalIllusionAbility ill)
                        ill.OnHallucinationSquashLanded(this, privTarget, hitAny, directHitAny, isBigBob, landPos);
            }

            // SecondaryId 3 = direct pancake crush (clean, no hit VFX); SecondaryId 2 = miss/splash-only (ground crack + rings).
            // All private hallucination squashes (both FoW squashes and Big Bob) reveal impact effects/sounds/shake ONLY
            // while their private target has Mystic Eyes open; on a lethal direct crush while eyes are closed, still emit
            // a silent flag so the victim's corpse flattens cleanly.
            if (!isHallucination || hallucinationRevealed)
            {
                EmitEvent(squash.Id, SimEventKind.ItemEffect, (int)ItemId.Squash,
                    secondaryId: SquashAbility.PackEventSecondary(directHitAny ? 3 : 2, privateTargetId, isBigBob: isBigBob, stalkerRevealed: isHallucination),
                    position: landPos);
            }
            else if (directHitAny && privTargetBefore != null && !privTargetBefore.IsAlive)
            {
                EmitEvent(squash.Id, SimEventKind.ItemEffect, (int)ItemId.Squash,
                    secondaryId: SquashAbility.PackEventSecondary(3, privateTargetId, isBigBob: isBigBob, stalkerRevealed: false),
                    position: landPos);
            }
        }

        // ── Apostle of Hitogami ("Апостол Хитогами") ────────────────────────

        public bool HasTeamInfestedBuilding(int team, int buildingId)
        {
            if (buildingId < 0) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team != team || u.Loadout != Loadouts.HitogamiRat) continue;
                var ratAb = HitogamiRatAbility.Of(u);
                if (ratAb != null && ratAb.Stage == HitogamiRatStage.Infested && ratAb.BuildingId == buildingId)
                    return true;
            }
            return false;
        }

        public bool HasTeamInfestedBuilding(Unit viewer, int buildingId)
        {
            if (viewer == null || buildingId < 0) return false;
            if (!IsFreeForAll) return HasTeamInfestedBuilding(viewer.Team, buildingId);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || !AreAllies(u, viewer) || u.Loadout != Loadouts.HitogamiRat) continue;
                var ratAb = HitogamiRatAbility.Of(u);
                if (ratAb != null && ratAb.Stage == HitogamiRatStage.Infested && ratAb.BuildingId == buildingId)
                    return true;
            }
            return false;
        }

        bool TryResolveInfestableBuilding(Unit hero, Vector2 point, out MapBuildingDef building)
        {
            building = null;
            if (hero == null || Nav == null || !Nav.IsLoaded) return false;
            if (!Nav.TryFindBuildingAtOrNear(point, maxDist: 160f, out var b)) return false;
            byte heroZone = Nav.ZoneId(hero.Position.X, hero.Position.Y);
            if (heroZone != MapNavGrid.ZoneOutside && b.Zone != heroZone) return false;
            if (HasTeamInfestedBuilding(hero, b.Id)) return false;
            building = b;
            return true;
        }

        internal bool HasAnySharedBuildingRift()
        {
            Span<BuildingRiftViewEntry> scratch = stackalloc BuildingRiftViewEntry[1];
            for (int uIdx = 0; uIdx < units.Count; uIdx++)
            {
                var u = units[uIdx];
                if (u == null) continue;
                if (BuildingRiftModifier.Of(u)?.HasActiveRifts == true)
                    return true;
                for (int i = 0; i < u.abilities.Count; i++)
                    if (u.abilities[i] is IBuildingRiftAbility bra && bra.CopyActiveBuildingRifts(scratch) > 0)
                        return true;
            }
            return false;
        }

        /// <summary>True when <paramref name="buildingId"/> already has an open building rift in the shared pool (Satsujinki Eyes or Nanatsuyoru).</summary>
        public bool HasSharedBuildingRift(int buildingId)
        {
            if (buildingId < 0) return false;
            Span<BuildingRiftViewEntry> scratch = stackalloc BuildingRiftViewEntry[12];
            for (int uIdx = 0; uIdx < units.Count; uIdx++)
            {
                var u = units[uIdx];
                if (u == null) continue;
                if (BuildingRiftModifier.Of(u)?.HasBuildingRift(buildingId) == true)
                    return true;
                for (int i = 0; i < u.abilities.Count; i++)
                {
                    if (u.abilities[i] is IBuildingRiftAbility bra)
                    {
                        int n = bra.CopyActiveBuildingRifts(scratch);
                        for (int r = 0; r < n; r++)
                            if (scratch[r].BuildingId == buildingId) return true;
                    }
                }
            }
            return false;
        }

        public bool HasOwnBuildingRift(Unit hero, int buildingId) =>
            hero != null && HasSharedBuildingRift(buildingId);

        bool TryResolveSliceableBuilding(Unit hero, Vector2 point, out MapBuildingDef building)
        {
            building = null;
            if (hero == null || Nav == null || !Nav.IsLoaded) return false;
            if (!Nav.TryFindBuildingAtOrNear(point, maxDist: 160f, out var b)) return false;
            byte heroZone = Nav.ZoneId(hero.Position.X, hero.Position.Y);
            if (heroZone != MapNavGrid.ZoneOutside && b.Zone != heroZone) return false;
            if (!BuildingRiftGeometry.CanSliceBuildingDef(this, b)) return false;
            if (HasOwnBuildingRift(hero, b.Id)) return false;
            building = b;
            return true;
        }

        bool TryResolveBuildingItemTarget(Unit hero, ItemId id, Vector2 point, out MapBuildingDef building) =>
            id == ItemId.Nanatsuyoru
                ? TryResolveSliceableBuilding(hero, point, out building)
                : TryResolveInfestableBuilding(hero, point, out building);

        bool ExecuteNanatsuyoru(Unit hero, int slot, Vector2 point, Vector2? originOverride = null)
        {
            if (!TryResolveSliceableBuilding(hero, point, out var building))
                return false;
            var origin = originOverride ?? hero.Position;
            float range = ItemCatalog.CastRange(ItemId.Nanatsuyoru);
            float distSq = building.DistanceToEdgeSq(origin, Nav.Cell * 0.5f, out var wallPoint);
            if (range > 0f && distSq > range * range)
                return false;

            // Probe on the aimed wall point while directing the cut cleanly into the building from the hero's side.
            Vector2 probePoint = building.DistanceToEdgeSq(point, Nav.Cell * 0.5f, out var clickedWall) <= 220f * 220f
                ? clickedWall
                : wallPoint;
            Vector2 toCenter = building.Center - origin;
            Vector2 centerDir = toCenter.LengthSquared() > 1e-4f ? Vector2.Normalize(toCenter) : SafeForward(hero);
            Vector2 toPoint = point - origin;
            Vector2 dir = toPoint.LengthSquared() > 32f * 32f && Vector2.Dot(toPoint, centerDir) > 0.25f * toPoint.Length()
                ? Vector2.Normalize(toPoint)
                : centerDir;

            if (!BuildingRiftGeometry.TryComputeSlice(
                    this, building, probePoint, dir, ItemCatalog.NanatsuyoruRiftHalfWidth,
                    out var entryA, out var exitB, out var cutOrigin, out var cutDir, relaxProbeTolerance: true)
                && !BuildingRiftGeometry.TryComputeSlice(
                    this, building, building.Center, centerDir,
                    ItemCatalog.NanatsuyoruRiftHalfWidth,
                    out entryA, out exitB, out cutOrigin, out cutDir, relaxProbeTolerance: true))
            {
                return false;
            }

            BreakInvisForItem(hero);
            StartItemCooldown(hero, slot, ItemId.Nanatsuyoru, ItemCatalog.NanatsuyoruCooldown);
            if (IsAuthority)
            {
                var mod = BuildingRiftModifier.Of(hero);
                if (mod == null)
                {
                    mod = new BuildingRiftModifier
                    {
                        Parent = hero,
                        Caster = hero,
                        Remaining = ItemCatalog.NanatsuyoruRiftDuration,
                    };
                    hero.modifiers.Add(mod);
                }
                mod.AddRift(building.Id, entryA, exitB, cutOrigin, cutDir,
                    ItemCatalog.NanatsuyoruRiftHalfWidth, ItemCatalog.NanatsuyoruRiftDuration);
            }

            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.Nanatsuyoru, position: cutOrigin);
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.Nanatsuyoru, position: cutOrigin);
            return true;
        }

        bool ExecuteHitogamiRat(Unit hero, int slot, Vector2 point, Vector2? originOverride = null)
        {
            if (!TryResolveInfestableBuilding(hero, point, out var building))
                return false;
            var origin = originOverride ?? hero.Position;
            float range = ItemCatalog.CastRange(ItemId.HitogamiRat);
            float distSq = building.DistanceToEdgeSq(origin, Nav.Cell * 0.5f, out var wallPoint);
            if (range > 0f && distSq > range * range)
                return false;

            BreakInvisForItem(hero);
            ConsumeItemCharge(hero, slot, ItemId.HitogamiRat, ItemCatalog.HitogamiRatCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.HitogamiRat, position: wallPoint);
            if (!IsAuthority) return true;

            var rat = SpawnOrReuseStrashilkaUnit(hero, Loadouts.HitogamiRat, building.Center);
            HitogamiRatAbility.Of(rat)?.StartInfest(this, rat, building);
            return true;
        }

        internal void DetonateHitogamiRat(Unit rat, Vector2 blastPos)
        {
            if (!IsAuthority || rat == null) return;
            var ownerHero = GetHero(rat) ?? rat;
            float radius = ItemCatalog.HitogamiRatExplosionRadius;
            float radiusSq = radius * radius;
            float blastDmg = ItemCatalog.HitogamiRatExplosionDamage;
            float poisonDur = ItemCatalog.HitogamiRatPoisonDuration;
            float poisonDps = ItemCatalog.HitogamiRatPoisonDps;
            float poisonTick = ItemCatalog.HitogamiRatPoisonTickInterval;
            int atkLevel = BoostItemCombatLevel(ownerHero, ItemCatalog.CombatLevelOf(ItemId.HitogamiRat));

            using (BeginItemDamageScope(ItemId.HitogamiRat))
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u.Kind == UnitKind.Ward || !CanHitEnemy(rat, u, isDirect: false)) continue;
                    if (Vector2.DistanceSquared(u.Position, blastPos) > radiusSq) continue;

                    var travel = TryDirection(blastPos, u.Position, out var td, out _) ? td : MasterCore.SafeForward(rat);
                    var def = ResolveDefense(u, atkLevel, travel, blastPos, canParry: false, out _, blockedDamage: blastDmg, attacker: ownerHero);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    ApplyMagicalDamage(ownerHero, u, blastDmg);
                    if (poisonDur > 0f && u.IsAlive && u.IsTargetable && !u.IsProtected && !u.IsComboProtected)
                    {
                        var poison = ApplyModifier<HitogamiPoisonModifier>(u, ownerHero, poisonDur);
                        if (poison != null)
                        {
                            poison.TotalDuration = poisonDur;
                            poison.DamagePerSecond = poisonDps;
                            poison.TickInterval = poisonTick;
                            poison.TickTimer = poisonTick;
                        }
                    }
                }
            }

            EmitEvent(rat.Id, SimEventKind.ItemEffect, (int)ItemId.HitogamiRat, secondaryId: 2, position: blastPos);
        }

        internal void ApplyHitogamiPoisonTick(Unit caster, Unit target, float rawDamage)
        {
            if (!IsAuthority || target == null || !target.IsAlive || rawDamage <= 0f) return;
            if (target.IsProtected || target.IsComboProtected) return;
            var ownerHero = GetHero(caster) ?? caster;
            using (BeginItemDamageScope(ItemId.HitogamiRat))
                ApplyMagicalDamage(ownerHero, target, rawDamage);
        }

        internal void SummonStrashilkaHunter(Unit ownerHero, Unit mine, Unit victim)
        {
            if (!IsAuthority || ownerHero == null || victim == null) return;
            var spawnPos = victim.Position - MasterCore.SafeForward(victim) * StrashilkaHunterAbility.SpawnBehind;
            var hunter = SpawnOrReuseStrashilkaUnit(ownerHero, Loadouts.StrashilkaHunter, spawnPos);
            StrashilkaHunterAbility.Of(hunter)?.StartHunt(this, hunter, mine, victim);
        }

        internal void SummonStrashilkaSquash(Unit ownerHero, Unit mine, Unit victim)
        {
            if (!IsAuthority || ownerHero == null || mine == null || victim == null) return;
            var squash = SpawnOrReuseStrashilkaUnit(ownerHero, Loadouts.Squash, mine.Position);
            SquashAbility.Of(squash)?.ArmFromChest(this, squash, victim);
        }

        internal Unit SpawnOrReuseObjective(Unit ownerHero, string loadout, Vector2 pos, float maxHp)
        {
            if (!IsAuthority || ownerHero == null) return null;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind == UnitKind.Objective && !u.IsAlive && u.Team == ownerHero.Team && u.Loadout == loadout)
                {
                    u.OwnerUnitId = ownerHero.Id;
                    u.BaseMaxHealth = maxHp;
                    u.MaxHealth = maxHp;
                    u.Health = maxHp;
                    u.MoveSpeed = 0f;
                    u.BaseTimeScale = 1f;
                    u.modifiers.Clear();
                    u.Dash = null;
                    u.Knockback = null;
                    u.MoveTarget = null;
                    ResetUnitTransientEventsAndProjectiles(u);
                    u.SnapPosition(pos, Tick);
                    for (int a = 0; a < u.abilities.Count; a++)
                    {
                        u.abilities[a].CooldownRemaining = 0f;
                        u.abilities[a].ResetSnapshotState();
                    }
                    SyncTimeScales();
                    return u;
                }
            }
            var spawned = Spawn(ownerHero.Team, pos, maxHp, 0f, loadout);
            spawned.Kind = UnitKind.Objective;
            spawned.OwnerUnitId = ownerHero.Id;
            spawned.LastTeleportTick = Tick;
            return spawned;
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
                    u.modifiers.Clear();
                    u.Dash = null;
                    u.Knockback = null;
                    u.MoveTarget = null;
                    ResetUnitTransientEventsAndProjectiles(u);
                    u.SnapPosition(pos, Tick);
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

        bool TryGetItemCastDirection(Unit hero, ItemId id, Vector2 point, int targetUnitId, out Vector2 dir, out bool needsTurn, out bool outOfRange, Vector2? originOverride = null)
        {
            dir = default;
            needsTurn = false;
            outOfRange = false;
            var origin = originOverride ?? hero.Position;
            bool fp = HasFirstPersonMode(hero) || originOverride.HasValue;
            switch (ItemCatalog.TargetKindOf(id))
            {
                case ItemTargetKind.UnitEnemy:
                {
                    var target = GetUnit(targetUnitId);
                    if (!CanHitEnemy(hero, target, isDirect: true) || IsCamouflagedFrom(target, hero) || !IsVisibleTo(target, hero))
                        return false;
                    float range = ItemCatalog.CastRange(id);
                    if (target.MaxHostileUnitTargetRange > 0f)
                        range = range > 0f ? Math.Min(range, target.MaxHostileUnitTargetRange) : target.MaxHostileUnitTargetRange;
                    var seen = SeenPosition(hero, target);
                    if (range > 0f && Vector2.DistanceSquared(origin, seen) > range * range)
                    {
                        outOfRange = true;
                        return true;
                    }
                    if (TryDirection(origin, seen, out dir, out _))
                        needsTurn = !fp && Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
                    return true;
                }
                case ItemTargetKind.PepsimanTarget:
                {
                    var target = GetUnit(targetUnitId);
                    if (!IsValidPepsimanCanTarget(hero, id, target))
                        return false;
                    float range = ItemCatalog.CastRange(id);
                    if (AreHostile(hero, target) && target.MaxHostileUnitTargetRange > 0f)
                        range = range > 0f ? Math.Min(range, target.MaxHostileUnitTargetRange) : target.MaxHostileUnitTargetRange;
                    if (range > 0f && Vector2.DistanceSquared(origin, target.Position) > range * range)
                    {
                        outOfRange = true;
                        return true;
                    }
                    if (TryDirection(origin, target.Position, out dir, out _))
                        needsTurn = !fp && Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
                    return true;
                }
                case ItemTargetKind.Building:
                {
                    if (!TryResolveBuildingItemTarget(hero, id, point, out var building))
                        return false;
                    float range = ItemCatalog.CastRange(id);
                    float distSq = building.DistanceToEdgeSq(origin, Nav.Cell * 0.5f, out var wallPoint);
                    if (range > 0f && distSq > range * range)
                    {
                        outOfRange = true;
                        return true;
                    }
                    if (TryDirection(origin, wallPoint, out dir, out _))
                        needsTurn = !fp && Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
                    return true;
                }
                case ItemTargetKind.Point:
                {
                    if (id != ItemId.BlinkDagger && id != ItemId.MegaBlinkShroom
                        && TryDirection(origin, point, out dir, out _))
                        needsTurn = !fp && Vector2.Dot(SafeForward(hero), dir) < ItemCastTurnToleranceCos;
                    return true;
                }
                case ItemTargetKind.NoTarget:
                    return true;
                default:
                    return false;
            }
        }

        bool TryGetItemChaseGoal(Unit hero, ItemId id, Vector2 point, int targetUnitId, out Vector2 goalPos)
        {
            goalPos = default;
            switch (ItemCatalog.TargetKindOf(id))
            {
                case ItemTargetKind.UnitEnemy:
                case ItemTargetKind.PepsimanTarget:
                {
                    var target = GetUnit(targetUnitId);
                    if (target == null) return false;
                    goalPos = target.Position;
                    return true;
                }
                case ItemTargetKind.Building:
                {
                    if (!TryResolveBuildingItemTarget(hero, id, point, out var building))
                        return false;
                    var chaseAnchor = id == ItemId.Nanatsuyoru ? point : hero.Position;
                    goalPos = building.TryFindNearestExit(chaseAnchor, out var exit, out _)
                        ? exit
                        : (building.TryFindNearestExit(hero.Position, out var heroExit, out _) ? heroExit : building.Center);
                    return true;
                }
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
            if (slotItem.IsEmpty || slotItem.Id != hero.PendingItemId || !slotItem.IsReady
                || Rounds.Duel.IsPreFight || IsItemLockedInDuel(hero, slotItem))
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
                int pendingSlot = hero.PendingItemSlot;
                var pendingId = hero.PendingItemId;
                var pendingPoint = hero.PendingItemPoint;
                int pendingTargetId = hero.PendingItemTargetId;
                if (TryGetItemChaseGoal(hero, pendingId, pendingPoint, pendingTargetId, out var goalPos)
                    && StepChaseMove(hero, goalPos))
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

        // ── Global Environment & Vision / True Sight ─────────────────────────

        /// <summary>True while any active ability forces the arena into night lighting.</summary>
        public bool IsNightForced
        {
            get
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || u.Kind != UnitKind.Hero) continue;
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a].ForcesNightSkyActive(u)) return true;
                }
                return false;
            }
        }

        /// <summary>True while the arena is at night: either a natural night round (rounds 2, 6, 10, ...) or forced night lighting.</summary>
        public bool IsNight =>
            IsNightForced || (Rounds.Enabled && Rounds.RoundNumber > 0 && ((Rounds.RoundNumber - 1) % 4 == 1));

        /// <summary>True while any active ability extinguishes night streetlights and lit windows across the arena.</summary>
        public bool AreNightLightsDisabled
        {
            get
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || u.Kind != UnitKind.Hero) continue;
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a].DisablesNightLightsActive(u)) return true;
                }
                return false;
            }
        }

        /// <summary>True while any active ability electrifies conductive map props.</summary>
        public bool AreConductivePropsElectrified
        {
            get
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == null || u.Kind != UnitKind.Hero) continue;
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a].ElectrifiesConductivePropsActive(u)) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// True when an opposing hero's active ability strips shared ally vision from <paramref name="team"/>
        /// and optionally caps personal vision radius via <paramref name="visionCap"/>.
        /// </summary>
        public bool TryGetEnemyVisionIsolation(int team, out float visionCap)
        {
            visionCap = -1f;
            if (team < 0) return false;
            EnsureAbilityCapabilities();
            if (!anyVisionIsolation) return false;
            bool isolated = false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.hasVisionIsolation || u.Kind != UnitKind.Hero || u.Team == team) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a].IsolatesEnemyVisionActive(u, out float cap))
                    {
                        isolated = true;
                        if (cap >= 0f && (visionCap < 0f || cap < visionCap))
                            visionCap = cap;
                    }
                }
            }
            return isolated;
        }

        /// <summary>
        /// True when an opposing hero's active ability strips shared ally vision from <paramref name="viewer"/>
        /// and optionally caps personal vision radius via <paramref name="visionCap"/> (FFA-aware).
        /// </summary>
        public bool TryGetEnemyVisionIsolation(Unit viewer, out float visionCap)
        {
            visionCap = -1f;
            if (viewer == null) return false;
            if (!IsFreeForAll) return TryGetEnemyVisionIsolation(viewer.Team, out visionCap);
            EnsureAbilityCapabilities();
            if (!anyVisionIsolation) return false;
            bool isolated = false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.hasVisionIsolation || u.Kind != UnitKind.Hero || !AreHostile(u, viewer)) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                {
                    if (u.abilities[a].IsolatesEnemyVisionActive(u, out float cap))
                    {
                        isolated = true;
                        if (cap >= 0f && (visionCap < 0f || cap < visionCap))
                            visionCap = cap;
                    }
                }
            }
            return isolated;
        }

        /// <summary>True when <paramref name="viewer"/> has died inside the Round 10 Tohno Mansion FFA and spectates the entire mansion without fog.</summary>
        public bool IsDeadMansionSpectator(Unit viewer) =>
            viewer != null && Rounds.TohnoMansionEvent.Active && !viewer.IsAlive;

        /// <summary>True when <paramref name="viewer"/> cannot see teammates outside personal line of sight (living fighter in Round 10 Mansion Event).</summary>
        public bool HidesOutOfSightAllies(Unit viewer) =>
            viewer != null && Rounds.TohnoMansionEvent.Active && viewer.IsAlive;

        /// <summary>True when <paramref name="viewer"/> currently has personal-only vision (no shared sight from allies, wards, base, or capture zone).</summary>
        public bool IsVisionIsolated(Unit viewer)
        {
            if (viewer == null) return false;
            if (Rounds.TohnoMansionEvent.Active) return true;
            if (TryGetEnemyVisionIsolation(viewer, out _)) return true;
            for (int i = 0; i < viewer.modifiers.Count; i++)
                if (viewer.modifiers[i].IsolatesOwnerVision) return true;
            return false;
        }

        static float BaseUnitVisionRadius(Unit unit) => unit.Kind switch
        {
            UnitKind.Hero or UnitKind.Decoy => HeroVisionRange,
            UnitKind.Master when unit.MasterState == MasterState.Active || unit.MasterState == MasterState.LenLastStand => MasterVisionRange,
            UnitKind.Summon when unit.Loadout != Loadouts.StrashilkaMine && unit.Loadout != Loadouts.StrashilkaHunter && unit.Loadout != Loadouts.Squash && unit.Loadout != Loadouts.HitogamiRat => MasterVisionRange,
            UnitKind.Objective when unit.Loadout == Loadouts.BigPepsiCanVehicle => HeroVisionRange,
            UnitKind.Objective when unit.Loadout == Loadouts.Pepsiman => 650f,
            UnitKind.Ward when unit.Loadout == Loadouts.WardObserver => ObserverWardVisionRange,
            _ => 0f,
        };

        public VisionProfile GetUnitVision(Unit unit)
        {
            if (unit == null || !unit.IsAlive || unit.IsHiddenByItem) return default;
            float baseRadius = BaseUnitVisionRadius(unit);
            if (baseRadius <= 0f) return default;
            float visionPct = 0f, visionFlat = 0f, visionCap = -1f;
            if (TryGetEnemyVisionIsolation(unit, out float isolatedCap) && isolatedCap >= 0f)
                visionCap = isolatedCap;
            if (unit.hasVisionModifierAbility)
            {
                for (int i = 0; i < unit.abilities.Count; i++)
                    if (unit.abilities[i] is IPassiveStatsAbility ps) visionFlat += ps.VisionRadiusBonus(this, unit);
            }
            bool inMansionEvent = Rounds.TohnoMansionEvent.Active;
            bool hasBeaconBoost = false;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                var m = unit.modifiers[i];
                if (m is MansionBeaconVisionModifier) hasBeaconBoost = true;
                visionPct += m.VisionRadiusPercent;
                visionFlat += m.VisionRadiusBonus;
                float cap = m.VisionRadiusCap;
                if (cap >= 0f && (visionCap < 0f || cap < visionCap))
                    visionCap = cap;
            }
            if (inMansionEvent)
            {
                bool isMansionTrigger = unit.Id == Rounds.TohnoMansionEvent.TriggerUnitId || HasMansionFullVision(unit);
                if (isMansionTrigger)
                {
                    // Trigger/schizo heroes keep their own full Mystic Eyes vision (not capped to 600 u);
                    // lighting a beacon temporarily lifts eroded eyes by +BeaconVisionBonus up to HeroVisionRange.
                    if (hasBeaconBoost && visionCap >= 0f && visionCap < HeroVisionRange)
                        visionCap = Math.Min(HeroVisionRange, visionCap + TohnoMansionEventState.BeaconVisionBonus);
                }
                else
                {
                    float baseMansionCap = TohnoMansionEventState.ComputeCurrentVisionCap(Rounds.TohnoMansionEvent.Elapsed);
                    float mansionCap = hasBeaconBoost
                        ? Math.Min(HeroVisionRange, baseMansionCap + TohnoMansionEventState.BeaconVisionBonus)
                        : baseMansionCap;
                    if (hasBeaconBoost && visionCap >= 0f && visionCap < mansionCap)
                        visionCap = Math.Min(mansionCap, visionCap + TohnoMansionEventState.BeaconVisionBonus);
                    visionCap = visionCap < 0f ? mansionCap : Math.Min(visionCap, mansionCap);
                }
            }
            baseRadius = Math.Max(0f, baseRadius + visionFlat);
            if (visionPct != 0f)
                baseRadius = Math.Max(0f, baseRadius * Math.Max(0f, 1f + visionPct / 100f));
            if (visionCap >= 0f)
                baseRadius = Math.Min(baseRadius, visionCap);
            if (unit.hasVisionModifierAbility)
            {
                for (int i = 0; i < unit.abilities.Count; i++)
                {
                    if (unit.abilities[i].TryModifyVision(unit, baseRadius, out var modified))
                    {
                        var clamped = visionCap >= 0f ? ClampVisionProfile(modified, visionCap) : modified;
                        return inMansionEvent && clamped.Unobstructed
                            ? VisionProfile.Circle(clamped.MaxRadius, unobstructed: false)
                            : clamped;
                    }
                }
            }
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

        static VisionProfile ScaleVisionProfile(VisionProfile profile, float multiplier)
        {
            float scale = Math.Clamp(multiplier, 0f, 1f);
            if (profile.IsDirectional)
                return VisionProfile.Directional(
                    profile.Radius * scale,
                    profile.ForwardRadius * scale,
                    profile.ForwardDir, profile.CosInner, profile.CosOuter,
                    profile.Unobstructed, profile.HideEnemyCone);
            return VisionProfile.Circle(profile.Radius * scale, profile.Unobstructed);
        }

        /// <summary>
        /// Returns true when any modifier on <paramref name="viewer"/> restricts how far <paramref name="viewer"/>
        /// can personally spot <paramref name="target"/> (ignoring ally/ward/base/zone shared sight for that target).
        /// </summary>
        public bool TryGetPersonalTargetVisionMultiplier(Unit viewer, Unit target, out float multiplier)
        {
            multiplier = 1f;
            if (viewer == null || target == null) return false;
            bool restricted = false;
            for (int i = 0; i < viewer.modifiers.Count; i++)
            {
                if (viewer.modifiers[i].TryGetPersonalTargetVisionMultiplier(target, out float m))
                {
                    restricted = true;
                    if (m < multiplier) multiplier = m;
                }
            }
            if (restricted) multiplier = Math.Clamp(multiplier, 0f, 1f);
            return restricted;
        }

        bool HasAnyEnemyPersonalTargetVisionCap(Unit target, int viewerTeam)
        {
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.IsAlive && u.Team == viewerTeam && TryGetPersonalTargetVisionMultiplier(u, target, out _))
                    return true;
            }
            return false;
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

        public bool HasModifierTrueSightRevealFor(Unit target, Unit viewer)
        {
            if (target == null || !target.IsAlive || viewer == null) return false;
            if (!IsFreeForAll) return HasModifierTrueSightReveal(target, viewer.Team);
            for (int i = 0; i < target.modifiers.Count; i++)
            {
                var m = target.modifiers[i];
                if (m.Caster != null && viewer.SharesOwner(m.Caster)
                    && (m is DustRevealModifier || m.RevealsParentWithTrueSightToTeam(viewer.Team)))
                    return true;
            }
            return false;
        }

        public bool HasTeamSight(Vector2 point, int viewerTeam, bool ignoreWardsAndZone = false)
        {
            if (Nav == null || !Nav.IsLoaded) return true;
            if (!ignoreWardsAndZone && Rounds.IsCaptureZoneActive
                && Vector2.DistanceSquared(point, Rounds.ZoneCenter) <= Rounds.ZoneRadius * Rounds.ZoneRadius)
                return true;
            if (Rounds.Enabled && (viewerTeam == 0 || viewerTeam == 1)
                && (Vector2.DistanceSquared(point, Rounds.SpawnOf(viewerTeam)) <= RoundState.BaseShopRadius * RoundState.BaseShopRadius
                    || (Rounds.Duel.IsActive && DuelState.IsInTeamLobby(viewerTeam, point))))
                return true;
            EnsureAbilityCapabilities();
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Team != viewerTeam) continue;
                if (!ignoreWardsAndZone && u.hasTeamVisionSpots)
                {
                    for (int a = 0; a < u.abilities.Count; a++)
                        if (u.abilities[a] is ITeamVisionSpotsAbility spots && spots.HasTeamVisionSpotAt(this, u, point))
                            return true;
                }
                if (!u.IsAlive || u.IsHiddenByItem) continue;
                if (ignoreWardsAndZone && u.Kind == UnitKind.Ward) continue;
                if (!u.hasVisionModifierAbility && u.modifiers.Count == 0)
                {
                    float baseR = BaseUnitVisionRadius(u);
                    if (baseR <= 0f || Vector2.DistanceSquared(u.Position, point) > baseR * baseR)
                        continue;
                    if (!anyVisionIsolation)
                    {
                        if (Nav.HasLineOfSight(u.Position, point))
                            return true;
                        continue;
                    }
                }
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
                if (!u.IsAlive || u.Team != viewerTeam || !u.hasTargetRevealAbility) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a].RevealsTargetWithTrueSight(u, target)) return true;
            }
            return false;
        }

        struct DustTrueSightZone
        {
            public Vector2 Center;
            public float Radius;
            public int Team;
            public int OwnerId;
            public float Remaining;
        }

        const int MaxDustTrueSightZones = 6;
        readonly DustTrueSightZone[] dustTrueSightZones = new DustTrueSightZone[MaxDustTrueSightZones];
        int dustTrueSightZoneCount;

        internal void RegisterDustTrueSightZone(Vector2 center, float radius, int team, float duration, int ownerId = -1)
        {
            if (duration <= 0f || radius <= 0f) return;
            if (dustTrueSightZoneCount >= MaxDustTrueSightZones)
            {
                for (int i = 1; i < dustTrueSightZoneCount; i++)
                    dustTrueSightZones[i - 1] = dustTrueSightZones[i];
                dustTrueSightZoneCount--;
            }
            dustTrueSightZones[dustTrueSightZoneCount++] = new DustTrueSightZone
            {
                Center = center,
                Radius = radius,
                Team = team,
                OwnerId = ownerId,
                Remaining = duration,
            };
        }

        internal void StepDustTrueSightZones(float dt)
        {
            for (int i = dustTrueSightZoneCount - 1; i >= 0; i--)
            {
                dustTrueSightZones[i].Remaining -= dt;
                if (dustTrueSightZones[i].Remaining <= Epsilon)
                {
                    for (int j = i + 1; j < dustTrueSightZoneCount; j++)
                        dustTrueSightZones[j - 1] = dustTrueSightZones[j];
                    dustTrueSightZoneCount--;
                }
            }
        }

        internal void ClearDustTrueSightZones() => dustTrueSightZoneCount = 0;

        internal void WriteDustTrueSightZones(System.IO.BinaryWriter w)
        {
            w.Write((byte)dustTrueSightZoneCount);
            for (int i = 0; i < dustTrueSightZoneCount; i++)
            {
                var z = dustTrueSightZones[i];
                w.Write(z.Center.X); w.Write(z.Center.Y);
                w.Write(z.Radius);
                w.Write((sbyte)z.Team);
                w.Write((short)z.OwnerId);
                w.Write(z.Remaining);
            }
        }

        internal void ReadDustTrueSightZones(System.IO.BinaryReader r)
        {
            byte count = r.ReadByte();
            if (count > MaxDustTrueSightZones)
                throw new System.IO.InvalidDataException("Bad dust true-sight zone count.");
            dustTrueSightZoneCount = count;
            for (int i = 0; i < count; i++)
            {
                float x = r.ReadSingle(), y = r.ReadSingle();
                float rad = r.ReadSingle();
                sbyte team = r.ReadSByte();
                short ownerId = r.ReadInt16();
                float rem = r.ReadSingle();
                if (!float.IsFinite(x) || !float.IsFinite(y) || !(rad > 0f && rad <= 5000f)
                    || team < -1 || team > 2 || ownerId < -1 || !(rem >= 0f && rem <= 120f))
                    throw new System.IO.InvalidDataException("Bad dust true-sight zone.");
                dustTrueSightZones[i] = new DustTrueSightZone
                {
                    Center = new Vector2(x, y),
                    Radius = rad,
                    Team = team,
                    OwnerId = ownerId,
                    Remaining = rem,
                };
            }
        }

        /// <summary>True if <paramref name="viewer"/> has True Sight over world point <paramref name="point"/> (FFA-aware).</summary>
        public bool HasTrueSightAtPoint(Vector2 point, Unit viewer)
        {
            if (viewer == null) return false;
            if (!IsFreeForAll) return HasTrueSightAtPoint(point, viewer.Team);
            int viewerOwnerId = Perception.OwnerHeroId(viewer);
            for (int i = 0; i < dustTrueSightZoneCount; i++)
            {
                var z = dustTrueSightZones[i];
                bool zoneMatch = z.OwnerId >= 0 && (z.OwnerId == viewerOwnerId || (GetUnit(z.OwnerId) is Unit zu && AreAllies(zu, viewer)));
                if (zoneMatch && Vector2.DistanceSquared(z.Center, point) <= z.Radius * z.Radius)
                    return true;
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || !AreAllies(u, viewer) || u.IsHiddenByItem) continue;
                if (u.Kind == UnitKind.Ward)
                {
                    var wm = WardModifier.Of(u);
                    if (wm != null && wm.TrueSightRadius > 0f
                        && Vector2.DistanceSquared(u.Position, point) <= wm.TrueSightRadius * wm.TrueSightRadius)
                        return true;
                    continue;
                }
                float modTsRadius = MaxModifierTrueSightAuraRadius(u);
                if (modTsRadius > 0f && Vector2.DistanceSquared(u.Position, point) <= modTsRadius * modTsRadius)
                    return true;
                if (!u.hasTrueSightAbility) continue;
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
                if (vision.MaxRadius > 0f && vision.Contains(u.Position, point)
                    && (vision.Unobstructed || Nav == null || !Nav.IsLoaded || Nav.HasLineOfSight(u.Position, point)))
                    return true;
            }
            return false;
        }

        /// <summary>True if <paramref name="viewerTeam"/> has True Sight over world point <paramref name="point"/> (Sentry ward, Dust of Appearance zone, or True Sight vision aura).</summary>
        public bool HasTrueSightAtPoint(Vector2 point, int viewerTeam)
        {
            if (viewerTeam < 0) return false;
            for (int i = 0; i < dustTrueSightZoneCount; i++)
            {
                var z = dustTrueSightZones[i];
                if (z.Team == viewerTeam && Vector2.DistanceSquared(z.Center, point) <= z.Radius * z.Radius)
                    return true;
            }
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team != viewerTeam || u.IsHiddenByItem) continue;
                if (u.Kind == UnitKind.Ward)
                {
                    var wm = WardModifier.Of(u);
                    if (wm != null && wm.TrueSightRadius > 0f
                        && Vector2.DistanceSquared(u.Position, point) <= wm.TrueSightRadius * wm.TrueSightRadius)
                        return true;
                    continue;
                }
                float modTsRadius = MaxModifierTrueSightAuraRadius(u);
                if (modTsRadius > 0f && Vector2.DistanceSquared(u.Position, point) <= modTsRadius * modTsRadius)
                    return true;
                if (!u.hasTrueSightAbility) continue;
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
                if (vision.MaxRadius > 0f && vision.Contains(u.Position, point)
                    && (vision.Unobstructed || Nav == null || !Nav.IsLoaded || Nav.HasLineOfSight(u.Position, point)))
                    return true;
            }
            return false;
        }

        /// <summary>True if any living allied Sentry ward, vision true-sight aura (e.g. Len's cat), Dust reveal, or target reveal exposes <paramref name="target"/> to <paramref name="viewerTeam"/>.</summary>
        public bool HasTrueSight(Unit target, int viewerTeam)
        {
            if (target == null || target.IgnoresTrueSight) return false;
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
                float modTs = MaxModifierTrueSightAuraRadius(u);
                if (modTs > 0f)
                {
                    float effTs = upgradedLen ? modTs * 0.5f : modTs;
                    if (Vector2.DistanceSquared(u.Position, target.Position) <= effTs * effTs)
                        return true;
                }
                if (!u.hasTrueSightAbility) continue;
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
            target != null && target.IsCamouflaged && target.Team != viewerTeam && (viewerTeam < 0 || !HasTrueSight(target, viewerTeam));

        /// <summary>True when <paramref name="target"/> is optically camouflaged and not exposed by True Sight for <paramref name="viewer"/>.</summary>
        public bool IsCamouflagedFrom(Unit target, Unit viewer)
        {
            if (viewer != null && viewer.PossessedByHeroId >= 0 && GetUnit(viewer.PossessedByHeroId) is Unit possessor && possessor.IsAlive)
                viewer = possessor;
            return target != null && target.IsCamouflaged && (viewer == null || (AreHostile(target, viewer) && !HasTrueSightFor(target, viewer)));
        }

        /// <summary>True when <paramref name="target"/> ignores non-direct AoE hits from <paramref name="attackerTeam"/>.</summary>
        public bool IsDirectOnlyFrom(Unit target, int attackerTeam) =>
            target != null && (target.IsDirectOnly || (target.IsCamouflageDirectOnly && IsCamouflagedFrom(target, attackerTeam)));

        /// <summary>True when <paramref name="target"/> ignores non-direct AoE hits from <paramref name="attacker"/>.</summary>
        public bool IsDirectOnlyFrom(Unit target, Unit attacker) =>
            target != null && (target.IsDirectOnly || (target.IsCamouflageDirectOnly && IsCamouflagedFrom(target, attacker)));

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

        /// <summary>True if <paramref name="viewer"/> personally has sight of <paramref name="point"/> (isolated vision excludes allies, wards, base, and capture zone).</summary>
        public bool HasSightFor(Unit viewer, Vector2 point, bool ignoreWardsAndZone = false)
        {
            if (viewer == null || IsDeadMansionSpectator(viewer)) return true;
            if (!IsVisionIsolated(viewer)) return HasTeamSight(point, viewer.Team, ignoreWardsAndZone);
            if (Nav == null || !Nav.IsLoaded) return true;
            if (!viewer.IsAlive || viewer.IsHiddenByItem) return false;
            var vision = GetUnitVision(viewer);
            return vision.MaxRadius > 0f && vision.Contains(viewer.Position, point)
                && (vision.Unobstructed || Nav.HasLineOfSight(viewer.Position, point, Rounds.TohnoMansionEvent.BlockedDoorSightMask));
        }

        /// <summary>True if <paramref name="viewer"/> personally has True Sight over <paramref name="target"/> (isolated vision excludes allies' wards and true-sight auras).</summary>
        public bool HasTrueSightFor(Unit target, Unit viewer)
        {
            if (target == null || target.IgnoresTrueSight) return false;
            if (viewer == null) return false;
            if (!IsVisionIsolated(viewer)) return HasTrueSight(target, viewer.Team);
            if (HasUnitTargetReveal(viewer, target) || HasModifierTrueSightRevealFor(target, viewer)) return true;
            if (!viewer.IsAlive || viewer.IsHiddenByItem) return false;
            float selfAura = MaxModifierTrueSightAuraRadius(viewer);
            if (selfAura > 0f)
            {
                float effSelfAura = HasUpgradedLenStealth(target) ? selfAura * 0.5f : selfAura;
                if (Vector2.DistanceSquared(viewer.Position, target.Position) <= effSelfAura * effSelfAura)
                    return true;
            }
            if (!viewer.hasTrueSightAbility) return false;
            bool grantsTrueSight = false;
            for (int a = 0; a < viewer.abilities.Count; a++)
            {
                if (viewer.abilities[a].GrantsTrueSightInVision(viewer))
                {
                    grantsTrueSight = true;
                    break;
                }
            }
            if (!grantsTrueSight) return false;
            var vision = GetUnitVision(viewer);
            return vision.MaxRadius > 0f && vision.Contains(viewer.Position, target.Position)
                && (vision.Unobstructed || Nav == null || !Nav.IsLoaded || Nav.HasLineOfSight(viewer.Position, target.Position, Rounds.TohnoMansionEvent.BlockedDoorSightMask));
        }

        internal static bool HasUnitTargetReveal(Unit viewer, Unit target)
        {
            if (viewer == null || !viewer.IsAlive || !viewer.hasTargetRevealAbility || target == null || !target.IsAlive) return false;
            for (int a = 0; a < viewer.abilities.Count; a++)
                if (viewer.abilities[a].RevealsTargetWithTrueSight(viewer, target)) return true;
            return false;
        }

        static float MaxModifierTrueSightAuraRadius(Unit unit)
        {
            if (unit == null) return 0f;
            float max = 0f;
            for (int i = 0; i < unit.modifiers.Count; i++)
            {
                float r = unit.modifiers[i].TrueSightAuraRadius;
                if (r > max) max = r;
            }
            return max;
        }

        internal bool HasTeamSharedEnemyInspection(int viewerTeam, Unit excludeUnit = null)
        {
            if (viewerTeam < 0 || IsFreeForAll) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == excludeUnit || u.Kind != UnitKind.Hero || u.Team != viewerTeam || u.ArePassivesDisabled) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IEnemyInspectionPassive p && p.SharesInspectionWithTeam(u))
                        return true;
            }
            return false;
        }

        internal bool HasTeamSharedEnemyGold(int viewerTeam, Unit excludeUnit = null)
        {
            if (viewerTeam < 0 || IsFreeForAll) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == excludeUnit || u.Kind != UnitKind.Hero || u.Team != viewerTeam || u.ArePassivesDisabled) continue;
                for (int a = 0; a < u.abilities.Count; a++)
                    if (u.abilities[a] is IEnemyInspectionPassive p && p.SharesInspectionWithTeam(u) && p.RevealsEnemyGold(u))
                        return true;
            }
            return false;
        }

        public static bool RevealsInvisibleStalkers(Unit viewer)
        {
            if (viewer == null || !viewer.IsAlive) return false;
            var abs = viewer.Abilities;
            for (int i = 0; i < abs.Count; i++)
                if (abs[i] is ILocalIllusionAbility ill && ill.RevealsInvisibleStalkers(viewer))
                    return true;
            return false;
        }

        /// <summary>True when <paramref name="target"/> is visible to <paramref name="viewer"/>, enforcing personal-only vision while isolated or per-target sight impairment.</summary>
        public bool IsVisibleTo(Unit target, Unit viewer)
        {
            if (target == null || !target.IsAlive || target.IsHiddenFromMap) return false;
            if (target.Loadout == Loadouts.Squash && SquashAbility.Of(target) is SquashAbility privSq && privSq.IsPrivateHallucination)
            {
                if (viewer == null || viewer.Id != privSq.PrivateTargetUnitId)
                    return false;
                if (!RevealsInvisibleStalkers(viewer))
                    return false;
                return HasSightFor(viewer, target.Position);
            }
            if (viewer == null) return true;
            if (viewer.PossessedByHeroId >= 0 && target != viewer && !target.SharesOwner(viewer)
                && GetUnit(viewer.PossessedByHeroId) is Unit possessor && possessor.IsAlive)
                return IsVisibleTo(target, possessor);
            if (AreAllies(target, viewer))
            {
                if (target == viewer || target.SharesOwner(viewer)) return true;
                if (!HidesOutOfSightAllies(viewer)) return true;
                if (target.Kind == UnitKind.Master && target.MasterState != MasterState.Active && target.MasterState != MasterState.LenLastStand)
                    return false;
                return HasSightFor(viewer, target.Position);
            }
            if (target.Loadout == Loadouts.StrashilkaMine && StrashilkaMineAbility.Of(target)?.Stage != StrashilkaMineStage.Opening)
                return false;
            if (target.Loadout == Loadouts.HitogamiRat && HitogamiRatAbility.Of(target)?.Stage == HitogamiRatStage.Infested)
                return false;
            if (IsDeadMansionSpectator(viewer)) return true;

            if (TryGetPersonalTargetVisionMultiplier(viewer, target, out float targetVisionMult))
            {
                if (!viewer.IsAlive || viewer.IsHiddenByItem) return false;
                var scaledVision = ScaleVisionProfile(GetUnitVision(viewer), targetVisionMult);
                if (scaledVision.MaxRadius <= 0f || !scaledVision.Contains(viewer.Position, target.Position))
                    return false;
                if (!scaledVision.Unobstructed && Nav != null && Nav.IsLoaded && !Nav.HasLineOfSight(viewer.Position, target.Position, Rounds.TohnoMansionEvent.BlockedDoorSightMask))
                    return false;
                return !target.IsInvisible || HasTrueSightFor(target, viewer);
            }

            if (!IsVisionIsolated(viewer)) return IsVisibleToTeam(target, viewer.Team);
            bool inMansionEvent = Rounds.TohnoMansionEvent.Active;
            bool selfRevealed = !inMansionEvent && ((target.RevealsOwnerToEnemies && !HasLenStealth(target)) || HasUnitTargetReveal(viewer, target));
            bool modFogReveal = !inMansionEvent && HasModifierFogReveal(target, viewer.Team);
            bool personalEnemyFog = !inMansionEvent && viewer.IsAlive && viewer.GrantsEnemyFogVision;
            bool fogBypass = selfRevealed || modFogReveal || (target.Kind != UnitKind.Ward
                && !(target.Kind == UnitKind.Master && target.MasterState != MasterState.Active && target.MasterState != MasterState.LenLastStand)
                && !IsBenchedInDuel(target)
                && personalEnemyFog);
            if (!fogBypass && !HasSightFor(viewer, target.Position, ignoreWardsAndZone: HasUpgradedLenStealth(target))) return false;
            return (selfRevealed && !target.IgnoresTrueSight) || !target.IsInvisible || HasTrueSightFor(target, viewer);
        }

        public bool IsVisibleToTeam(Unit target, int viewerTeam)
        {
            if (target == null || !target.IsAlive || target.IsHiddenFromMap) return false;
            if (target.Loadout == Loadouts.Squash && SquashAbility.Of(target)?.IsPrivateHallucination == true)
                return false;
            if (IsFreeForAll)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsAlive || u.IsHiddenByItem || u.Kind == UnitKind.Ward || !AreHostile(u, target)) continue;
                    if (IsVisibleTo(target, u)) return true;
                }
                return false;
            }
            if (target.Team == viewerTeam) return true;
            if (target.Loadout == Loadouts.StrashilkaMine && StrashilkaMineAbility.Of(target)?.Stage != StrashilkaMineStage.Opening)
                return false;
            if (target.Loadout == Loadouts.HitogamiRat && HitogamiRatAbility.Of(target)?.Stage == HitogamiRatStage.Infested)
                return false;
            bool selfRevealed = (target.RevealsOwnerToEnemies && !HasLenStealth(target)) || HasTeamTargetReveal(target, viewerTeam);
            bool modFogReveal = HasModifierFogReveal(target, viewerTeam);
            bool fogBypass = selfRevealed || modFogReveal || (target.Kind != UnitKind.Ward
                && !(target.Kind == UnitKind.Master && target.MasterState != MasterState.Active && target.MasterState != MasterState.LenLastStand)
                && !IsBenchedInDuel(target)
                && HasTeamEnemyFogVision(viewerTeam));
            if (!fogBypass && !HasTeamSight(target.Position, viewerTeam, ignoreWardsAndZone: HasUpgradedLenStealth(target))) return false;
            return (selfRevealed && !target.IgnoresTrueSight) || !target.IsInvisible || HasTrueSight(target, viewerTeam);
        }

        /// <summary>True when any opposing team or living opposing unit currently sees <paramref name="target"/> (respecting Fog of War, True Sight, and vision isolation).</summary>
        public bool IsVisibleToAnyEnemy(Unit target)
        {
            if (target == null || !target.IsAlive || target.IsHiddenByItem)
                return false;
            if (target.Loadout == Loadouts.Squash && SquashAbility.Of(target)?.IsPrivateHallucination == true)
                return false;
            if (IsFreeForAll)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsAlive || u.IsHiddenByItem || u.Kind == UnitKind.Ward || !AreHostile(u, target)) continue;
                    if (IsVisibleTo(target, u)) return true;
                }
                return false;
            }
            if (Nav != null && Nav.IsLoaded)
            {
                uint checkedTeams = 0u;
                if (Rounds.Enabled && (target.Team == 0 || target.Team == 1))
                {
                    int opp = 1 - target.Team;
                    if (!TryGetEnemyVisionIsolation(opp, out _) && !HasAnyEnemyPersonalTargetVisionCap(target, opp))
                    {
                        checkedTeams |= 1u << opp;
                        if (IsVisibleToTeam(target, opp))
                            return true;
                    }
                }
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsAlive || u.Team == target.Team) continue;
                    int team = u.Team;
                    if (TryGetEnemyVisionIsolation(team, out _) || HasAnyEnemyPersonalTargetVisionCap(target, team))
                    {
                        if (u.Kind != UnitKind.Ward && IsVisibleTo(target, u))
                            return true;
                        continue;
                    }
                    if ((uint)team < 32u)
                    {
                        uint bit = 1u << team;
                        if ((checkedTeams & bit) != 0) continue;
                        checkedTeams |= bit;
                    }
                    if (IsVisibleToTeam(target, team))
                        return true;
                }
                return false;
            }

            bool selfRevealed = target.RevealsOwnerToEnemies && !HasLenStealth(target);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team == target.Team || u.IsHiddenByItem) continue;
                if (u.Kind == UnitKind.Ward && IsVisionIsolated(u)) continue;
                if (TryGetPersonalTargetVisionMultiplier(u, target, out _))
                {
                    if (u.Kind != UnitKind.Ward && IsVisibleTo(target, u))
                        return true;
                    continue;
                }
                var vision = GetUnitVision(u);
                if (vision.MaxRadius > 0f && vision.Contains(u.Position, target.Position)
                    && (selfRevealed || !target.IsInvisible || HasTrueSightFor(target, u)))
                    return true;
            }
            return false;
        }
    }
}
