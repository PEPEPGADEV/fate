using System;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class Simulation
    {
        public const float WardAttackRange = 200f;
        public const float WardAttackInterval = 0.6f;
        public const float HeroAttackInterval = 1.5f;
        public const float HeroAttackPoint = 0.35f;
        public const float HeroAttackAcquireRange = 400f;
        public const float HeroVisionRange = 1800f;
        public const float MasterVisionRange = 1200f;
        public const float ObserverWardVisionRange = 1600f;

        public bool HasTeamSight(Vector2 point, int viewerTeam)
        {
            if (Nav == null || !Nav.IsLoaded) return true;
            if (Rounds.Enabled && Rounds.HasCaptureZone
                && Vector2.DistanceSquared(point, Rounds.ZoneCenter) <= Rounds.ZoneRadius * Rounds.ZoneRadius)
                return true;
            if (Rounds.Enabled && (viewerTeam == 0 || viewerTeam == 1)
                && Vector2.DistanceSquared(point, Rounds.SpawnOf(viewerTeam)) <= RoundState.BaseShopRadius * RoundState.BaseShopRadius)
                return true;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team != viewerTeam || u.IsHiddenByItem) continue;
                float radius = u.Kind switch
                {
                    UnitKind.Hero or UnitKind.Decoy => HeroVisionRange,
                    UnitKind.Master when u.MasterState == MasterState.Active || u.MasterState == MasterState.LenLastStand => MasterVisionRange,
                    UnitKind.Summon => MasterVisionRange,
                    UnitKind.Ward when u.Loadout == Loadouts.WardObserver => ObserverWardVisionRange,
                    _ => 0f,
                };
                if (radius > 0f && Vector2.DistanceSquared(u.Position, point) <= radius * radius
                    && Nav.HasLineOfSight(u.Position, point))
                    return true;
            }
            return false;
        }

        /// <summary>True if any living allied Sentry ward reveals <paramref name="target"/> to <paramref name="viewerTeam"/>.</summary>
        public bool HasTrueSight(Unit target, int viewerTeam)
        {
            if (target == null) return false;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kind != UnitKind.Ward || !u.IsAlive || u.Team != viewerTeam) continue;
                var wm = WardModifier.Of(u);
                if (wm != null && wm.TrueSightRadius > 0f
                    && Vector2.DistanceSquared(u.Position, target.Position) <= wm.TrueSightRadius * wm.TrueSightRadius)
                    return true;
            }
            return false;
        }

        public bool IsVisibleToTeam(Unit target, int viewerTeam)
        {
            if (target == null || !target.IsAlive || target.IsHiddenByItem) return false;
            if (target.Team == viewerTeam) return true;
            if (!HasTeamSight(target.Position, viewerTeam)) return false;
            return !target.IsInvisible || HasTrueSight(target, viewerTeam);
        }

        float SharedCooldownRemaining(Unit hero, ItemId id)
        {
            string group = ItemCatalog.SharedCooldownGroup(id);
            if (group == null) return 0f;
            float max = 0f;
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                var slot = hero.inventory[s];
                if (!slot.IsEmpty && ItemCatalog.SharedCooldownGroup(slot.Id) == group && slot.CooldownRemaining > max)
                    max = slot.CooldownRemaining;
            }
            return max;
        }

        void StartItemCooldown(Unit hero, int slot, ItemId id, float cd)
        {
            if (Wtf) cd = 0f;
            if (slot >= 0 && slot < hero.inventory.Length && hero.inventory[slot].Id == id)
            {
                hero.inventory[slot].CooldownRemaining = cd;
                hero.inventory[slot].RefundRemaining = 0f;
            }

            string group = ItemCatalog.SharedCooldownGroup(id);
            if (group == null || cd <= 0f) return;
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                if (s == slot || hero.inventory[s].IsEmpty) continue;
                if (ItemCatalog.SharedCooldownGroup(hero.inventory[s].Id) == group)
                    hero.inventory[s].CooldownRemaining = Math.Max(hero.inventory[s].CooldownRemaining, cd);
            }
        }

        void ConsumeItemCharge(Unit hero, int slot, ItemId id, float cd)
        {
            int charges = hero.inventory[slot].Charges - 1;
            if (charges <= 0)
            {
                hero.inventory[slot].Clear();
                StartItemCooldown(hero, -1, id, cd);
            }
            else
            {
                hero.inventory[slot].Charges = (byte)charges;
                hero.inventory[slot].RefundRemaining = 0f;
                StartItemCooldown(hero, slot, id, cd);
            }
        }

        public bool UseItem(Unit unit, int slot, Vector2 point = default, int targetUnitId = -1)
        {
            if (Paused || Rounds.InBuyPhase) return false;
            if (unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive || unit.IsStunned
                || unit.IsSilenced || unit.IsComboProtected
                || VanishStepModifier.Of(unit) != null)
                return false;
            if (slot < 0 || slot >= ItemCatalog.MainSlotCount) return false;
            var item = unit.inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id) || !item.IsReady) return false;

            var master = GetMaster(unit);
            bool upgradedIlya = master?.Loadout == Loadouts.Ilyasviel && master.MasterUpgraded;
            if (!ItemCatalog.IsImmediate(item.Id, upgradedIlya) && (unit.Casting != null || unit.Dash != null || unit.LockRemaining > 0f))
                return false;

            switch (item.Id)
            {
                case ItemId.ZelretchSword:
                    BreakInvisForItem(unit);
                    ExecuteZelretchSword(unit, slot);
                    return true;
                case ItemId.HolyGrailAntiStun:
                    BreakInvisForItem(unit);
                    ExecuteAntiStun(unit, slot);
                    return true;
                case ItemId.PigBrick:
                    return ExecutePigBrick(unit, slot, targetUnitId);
                case ItemId.PigBrickPoint:
                    BreakInvisForItem(unit);
                    ExecutePigBrickPoint(unit, slot, point);
                    return true;
                case ItemId.FatePig:
                    BreakInvisForItem(unit);
                    ExecuteFatePig(unit, slot, point);
                    return true;
                case ItemId.GuardCharm:
                    BreakInvisForItem(unit);
                    ExecuteGuardCharm(unit, slot);
                    return true;
                case ItemId.VanishStep:
                    BreakInvisForItem(unit);
                    ExecuteVanishStep(unit, slot, point, upgradedIlya);
                    return true;
                case ItemId.TohsakaTokiomi:
                case ItemId.Bat:
                case ItemId.Kawarimi:
                    BreakInvisForItem(unit);
                    ExecuteReactionCharmCast(unit, slot, item.Id);
                    return true;
                case ItemId.WardObserver:
                case ItemId.WardSentry:
                    BreakInvisForItem(unit);
                    ExecutePlantWard(unit, slot, item.Id, point);
                    return true;
                case ItemId.DanteClock:
                    BreakInvisForItem(unit);
                    ExecuteDanteClock(unit, slot);
                    return true;
                case ItemId.Strashilka:
                    BreakInvisForItem(unit);
                    ExecuteStrashilka(unit, slot, point);
                    return true;
                default:
                    return false;
            }
        }

        static void BreakInvisForItem(Unit unit) =>
            unit.modifiers.RemoveAll(m => m is InvisibleModifier);

        void ExecuteZelretchSword(Unit hero, int slot)
        {
            var master = GetMaster(hero);
            bool upgraded = master?.MasterUpgraded == true;

            float refreshed = 0f;
            for (int i = 0; i < hero.abilities.Count; i++)
            {
                var a = hero.abilities[i];
                if (upgraded) a.ResetRoundUsage();
                if (!upgraded && a.IsCombo) continue;
                if (a.CooldownRemaining > 0f)
                {
                    refreshed += a.CooldownRemaining;
                    a.CooldownRemaining = 0f;
                }
            }
            for (int i = 0; i < hero.inventory.Length; i++)
            {
                if (i == slot || hero.inventory[i].IsEmpty) continue;
                if (hero.inventory[i].CooldownRemaining > 0f)
                {
                    refreshed += hero.inventory[i].CooldownRemaining;
                    hero.inventory[i].CooldownRemaining = 0f;
                }
            }

            float cd = Wtf ? 0f
                : upgraded ? (refreshed > 0f ? refreshed : ItemCatalog.ZelretchEmptyCooldown)
                : ItemCatalog.ZelretchCooldown;
            hero.inventory[slot].CooldownRemaining = cd;
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.ZelretchSword);
        }

        void ExecuteAntiStun(Unit hero, int slot)
        {
            float duration = ItemCatalog.AntiStunDuration;
            var mod = ApplyModifier<AntiStunModifier>(hero, hero, duration);
            if (mod != null) mod.TotalDuration = duration;
            ConsumeItemCharge(hero, slot, ItemId.HolyGrailAntiStun, ItemCatalog.AntiStunCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.HolyGrailAntiStun);
        }

        // ── Pig Brick / Point / Fate Pig (items/pig_brick.lua) ───────────────

        bool ExecutePigBrick(Unit hero, int slot, int targetUnitId)
        {
            var target = GetUnit(targetUnitId);
            if (!CanHitEnemy(hero, target, isDirect: true) || !IsVisibleToTeam(target, hero.Team))
                return false;
            float range = ItemCatalog.CastRange(ItemId.PigBrick);
            if (Vector2.DistanceSquared(hero.Position, SeenPosition(hero, target)) > range * range)
                return false;

            BreakInvisForItem(hero);
            var p = ProjectileParams.Tracking(target.Id, ItemCatalog.PigBrickRadius,
                BoostCombatLevel(hero, ItemCatalog.CombatLevelOf(ItemId.PigBrick)));
            LaunchTrackingProjectile(hero, null, target, ItemCatalog.PigBrickSpeed,
                ItemCatalog.PigBrickLifetime, p, sourceItem: ItemId.PigBrick);
            ConsumeItemCharge(hero, slot, ItemId.PigBrick, ItemCatalog.PigBrickCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.PigBrick);
            return true;
        }

        void ExecutePigBrickPoint(Unit hero, int slot, Vector2 point)
        {
            var dir = TryDirection(hero.Position, point, out var d, out _) ? d : MasterCore.SafeForward(hero);
            float dist = ItemCatalog.PigBrickPointDistance;
            float speed = ItemCatalog.PigBrickSpeed;
            var p = ProjectileParams.Linear(ItemCatalog.PigBrickRadius,
                BoostCombatLevel(hero, ItemCatalog.CombatLevelOf(ItemId.PigBrickPoint)), destroyOnHit: true);
            LaunchProjectile(hero, null, dir, speed, dist, dist / Math.Max(1f, speed) + 0.1f, p, sourceItem: ItemId.PigBrickPoint);
            ConsumeItemCharge(hero, slot, ItemId.PigBrickPoint, ItemCatalog.PigBrickCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.PigBrickPoint);
        }

        void ExecuteFatePig(Unit hero, int slot, Vector2 point)
        {
            var dir = TryDirection(hero.Position, point, out var d, out _) ? d : MasterCore.SafeForward(hero);
            float speed = ItemCatalog.FatePigSpeed;
            float duration = ItemCatalog.FatePigChargeTime;
            var p = ProjectileParams.Linear(64f,
                BoostCombatLevel(hero, ItemCatalog.CombatLevelOf(ItemId.FatePig)), destroyOnHit: false);
            LaunchProjectile(hero, null, dir, speed, speed * duration * 2f, duration, p, sourceItem: ItemId.FatePig);
            ConsumeItemCharge(hero, slot, ItemId.FatePig, ItemCatalog.FatePigCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.FatePig);
        }

        void OnItemProjectileHit(Unit source, Projectile p, Unit target)
        {
            if (p.SourceItem != ItemId.PigBrick && p.SourceItem != ItemId.PigBrickPoint) return;
            EmitEvent(target.Id, SimEventKind.ItemEffect, (int)ItemId.PigBrick, position: target.Position);
            bool direct = p.Params.DirectOnly;
            activeDamageAbilityCode = -(int)p.SourceItem - 2;
            try { ApplyMagicalDamage(source, target, ItemCatalog.PigBrickDamage, isDirect: direct); }
            finally { activeDamageAbilityCode = int.MinValue; }
            if (!target.IsAlive || !target.IsTargetable) return;
            ApplyModifier<StunModifier>(target, source, ItemCatalog.PigBrickStunDuration, isDirect: direct);
            ApplyKnockback(target, source, p.Direction, ItemCatalog.PigBrickKnockbackDistance, ItemCatalog.PigBrickKnockbackDuration, isDirect: direct);
        }

        bool OnItemProjectileParried(Unit source, Projectile p, Unit parrier) =>
            p.SourceItem == ItemId.FatePig;

        void OnItemProjectileFinish(Unit source, Projectile p, ProjectileEnd reason)
        {
            if (p.SourceItem != ItemId.FatePig || reason == ProjectileEnd.Manual) return;
            float charge = p.Duration > 0f ? Math.Clamp(p.Elapsed / p.Duration, 0f, 1f) : 1f;
            float radius = ItemCatalog.FatePigMaxRadius * charge;
            if (radius <= 0f) return;

            EmitEvent(source?.Id ?? 0, SimEventKind.ItemEffect, (int)ItemId.FatePig, position: p.Position);

            float maxDmg = ItemCatalog.FatePigMaxDamage * charge;
            float maxStun = ItemCatalog.FatePigMaxStun * charge;
            float r2 = radius * radius;
            activeDamageAbilityCode = -(int)ItemId.FatePig - 2;
            try
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsTargetable || u.IsComboProtected || u.IsDirectOnly) continue;
                    var uPos = source != null && !p.Parried && u.Team != source.Team ? SeenPosition(source, u) : u.Position;
                    float d2 = Vector2.DistanceSquared(uPos, p.Position);
                    if (d2 > r2) continue;
                    float falloff = Math.Max(0f, 1f - MathF.Sqrt(d2) / radius);
                    if (falloff <= 0f) continue;
                    ApplyMagicalDamage(source, u, maxDmg * falloff);
                    float stun = maxStun * falloff;
                    if (stun > 0f && u.IsAlive && u.IsTargetable)
                        ApplyModifier<StunModifier>(u, source, stun);
                }
            }
            finally
            {
                activeDamageAbilityCode = int.MinValue;
            }
        }

        // ── Guard Charm (items/guard_charm.lua) ──────────────────────────────

        void ExecuteGuardCharm(Unit hero, int slot)
        {
            int lvl = BoostCombatLevel(hero, ItemCatalog.GuardCharmLevel);
            ApplyDefense(hero, hero, lvl, ItemCatalog.GuardCharmDuration, 360f, ParryKind.None, persistent: true);
            StartItemCooldown(hero, slot, ItemId.GuardCharm, ItemCatalog.GuardCharmCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.GuardCharm);
        }

        // ── Vanish Step (items/vanish_step.lua) ──────────────────────────────

        void ExecuteVanishStep(Unit hero, int slot, Vector2 point, bool instant)
        {
            float delay = instant ? 0f : ItemCatalog.VanishStepHideDelay;
            float duration = ItemCatalog.VanishStepHideDuration;
            float range = ItemCatalog.VanishStepBlinkRange;

            StartItemCooldown(hero, slot, ItemId.VanishStep, ItemCatalog.VanishStepCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.VanishStep);

            if (!IsAuthority) return;
            hero.modifiers.RemoveAll(m => m is VanishStepModifier);
            var mod = new VanishStepModifier
            {
                Parent = hero,
                Caster = hero,
                TargetPoint = point,
                BlinkRange = range,
                HideDelay = delay,
                HideDuration = duration,
                Remaining = delay > 0f ? delay : duration,
                Hidden = false,
            };
            hero.modifiers.Add(mod);
            if (delay <= 0f)
            {
                ActivateVanishHide(hero, mod);
            }
            else
            {
                hero.MoveTarget = null;
                hero.AttackWardId = -1;
                hero.AttackSwingRemaining = 0f;
            }
        }

        internal void ActivateVanishHide(Unit hero, VanishStepModifier vanish)
        {
            vanish.Hidden = true;
            vanish.Remaining = vanish.HideDuration;
            if (!hero.IsAlive) return;
            hero.MoveTarget = null;
            hero.AttackWardId = -1;
            hero.AttackSwingRemaining = 0f;
            var offset = vanish.TargetPoint - hero.Position;
            float len = offset.Length();
            if (len > vanish.BlinkRange && len > 1e-4f)
                offset = offset / len * vanish.BlinkRange;
            var dest = ClampBlink(hero.Position, hero.Position + offset);
            if (!hero.IsAnchored)
            {
                DisplaceUnit(hero);
                hero.LastTeleportTick = Tick;
                hero.Position = dest;
            }
        }

        // ── Reaction Charms (items/reaction_charms.lua) ──────────────────────

        void ExecuteReactionCharmCast(Unit hero, int slot, ItemId charmId)
        {
            if (IsAuthority)
            {
                hero.modifiers.RemoveAll(m => m is ReactionCharmModifier);
                hero.modifiers.Add(new ReactionCharmModifier
                {
                    Parent = hero,
                    Caster = hero,
                    CharmId = charmId,
                    DamageThreshold = ItemCatalog.ReactionCharmThreshold,
                    TotalDuration = ItemCatalog.ReactionCharmDuration,
                    Remaining = ItemCatalog.ReactionCharmDuration,
                });
            }
            StartItemCooldown(hero, slot, charmId, ItemCatalog.ReactionCharmCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)charmId);
        }

        void OnReactionCharmDamage(Unit attacker, Unit target, float rawAmount)
        {
            var charm = ReactionCharmModifier.Of(target);
            if (charm == null || charm.Triggered || rawAmount <= charm.DamageThreshold) return;
            charm.Triggered = true;
            charm.AttackerId = attacker?.Id ?? -1;
            charm.TriggerDelayRemaining = 0.03f;
            if (target.HasBlackMarketGuard)
            {
                charm.StunGuardActive = true;
                target.modifiers.RemoveAll(m => m is StunModifier stun && stun.CreatedTick >= Tick);
            }
        }

        internal void ExecuteReactionCharm(Unit parent, ReactionCharmModifier charm)
        {
            if (!IsAuthority || !parent.IsAlive) return;
            Dispel(parent, strong: false, buffs: false, debuffs: true);

            switch (charm.CharmId)
            {
                case ItemId.TohsakaTokiomi:
                {
                    EmitEvent(parent.Id, SimEventKind.ItemEffect, (int)ItemId.TohsakaTokiomi, position: parent.Position);
                    float radius = ItemCatalog.TohsakaRadius;
                    float r2 = radius * radius;
                    float stun = ItemCatalog.TohsakaStunDuration;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var enemy = units[i];
                        if (!CanHitEnemy(parent, enemy, isDirect: false)) continue;
                        if (Vector2.DistanceSquared(SeenPosition(parent, enemy), parent.Position) <= r2)
                            ApplyModifier<StunModifier>(enemy, parent, stun);
                    }
                    break;
                }
                case ItemId.Bat:
                {
                    var attacker = charm.AttackerId >= 0 ? GetUnit(charm.AttackerId) : null;
                    if (attacker == null || !attacker.IsAlive || attacker.Team == parent.Team || !IsVisibleToTeam(attacker, parent.Team)) return;
                    var behind = attacker.Position - MasterCore.SafeForward(attacker) * ItemCatalog.BatBehindDistance;
                    if (!MasterCore.TryTeleportHero(this, parent, behind)) return;
                    Face(parent, attacker.Position - parent.Position, instant: true);
                    EmitEvent(parent.Id, SimEventKind.ItemEffect, (int)ItemId.Bat, position: parent.Position);
                    break;
                }
                case ItemId.Kawarimi:
                {
                    if (parent.IsAnchored) return;
                    var oldPos = parent.Position;
                    uint seed = (uint)(Tick * 2654435761u ^ (uint)(parent.Id * 40503) ^ 0x9E3779B9u);
                    seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                    float angle = (seed & 0xFFFFu) / 65536f * (2f * MathF.PI);
                    seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                    float frac = (seed & 0xFFFFu) / 65536f;
                    float minR = ItemCatalog.KawarimiMinRadius;
                    float maxR = ItemCatalog.KawarimiMaxRadius;
                    float dist = minR + (maxR - minR) * frac;
                    var offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * dist;
                    EmitEvent(parent.Id, SimEventKind.ItemEffect, (int)ItemId.Kawarimi, position: oldPos);
                    MasterCore.TryTeleportHero(this, parent, oldPos + offset);
                    break;
                }
            }
        }

        // ── Dante's Clock (items/dante_clock.lua) ────────────────────────────

        void ExecuteDanteClock(Unit hero, int slot)
        {
            float duration = ItemCatalog.DanteClockDuration;
            if (IsAuthority)
            {
                hero.modifiers.RemoveAll(m => m is DanteClockModifier);
                hero.RoundRevivePending = true;
                var zd = ZenitsuD.Of(hero);
                hero.modifiers.Add(new DanteClockModifier
                {
                    Parent = hero,
                    Caster = hero,
                    Remaining = duration,
                    TotalDuration = duration,
                    SavedHealth = hero.Health,
                    SavedZenitsuCharge = zd != null ? zd.StoredCharge : -1f,
                });
            }
            StartItemCooldown(hero, slot, ItemId.DanteClock, ItemCatalog.DanteClockCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.DanteClock);
        }

        internal void FinishDanteClock(Unit hero, DanteClockModifier dante)
        {
            hero.RoundRevivePending = false;
            if (!IsAuthority) return;
            if (!hero.IsAlive)
            {
                var pos = hero.Position;
                if (Nav != null && Nav.IsLoaded) pos = Nav.NearestFree(pos, MapNavGrid.ZoneArena);
                hero.Position = FindClearSpace(hero, pos);
                hero.LastTeleportTick = Tick;
                hero.Casting = null;
                hero.Dash = null;
                hero.Knockback = null;
                hero.MoveTarget = null;
                hero.LockRemaining = 0f;
                hero.ClearBufferedOrders();
            }
            hero.Health = Math.Clamp(dante.SavedHealth, 1f, hero.MaxHealth);
            if (dante.SavedZenitsuCharge >= 0f && ZenitsuD.Of(hero) is ZenitsuD zd)
                zd.StoredCharge = Math.Clamp(dante.SavedZenitsuCharge, 0f, zd.MaxCharge);
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.DanteClock, position: hero.Position);
        }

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

        bool IssueAttackTarget(Unit hero, Unit target)
        {
            if (Paused || Rounds.InBuyPhase) return false;
            if (!IsValidAttackTarget(hero, target) || !IsVisibleToTeam(target, hero.Team))
                return false;
            CancelDashOnOrder(hero);
            if (HasLenOrderCancel(hero) && hero.Casting != null && !hero.Casting.IsCombo && !hero.IsStunned)
                CancelCast(hero, startCooldown: false);
            else if (hero.Casting != null && hero.Casting.CancelsOnMoveOrOtherCast)
                CancelCast(hero, startCooldown: true);
            if (!CanAct(hero)) return false;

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
            if (IssueMove(hero, target.Position))
            {
                hero.AttackWardId = target.Id;
                return true;
            }
            return false;
        }

        bool StepWardAttack(Unit hero, float dt)
        {
            var target = GetUnit(hero.AttackWardId);
            if (!IsValidAttackTarget(hero, target) || !IsVisibleToTeam(target, hero.Team))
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
            hero.WardAttackCooldown = Math.Max(0f, HeroAttackInterval - HeroAttackPoint);
            hero.modifiers.RemoveAll(m => m is InvisibleModifier);
            if (!IsAuthority) return;
            ApplyDamage(hero, target, hero.Agility, isDirect: true);
            if (!target.IsAlive)
                hero.AttackWardId = -1;
        }

        void TryStrikeWard(Unit hero, Unit ward)
        {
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
    }
}
