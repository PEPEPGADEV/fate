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
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i].TryModifyVision(unit, baseRadius, out var modified))
                    return modified;
            return VisionProfile.Circle(baseRadius);
        }

        public bool HasTeamSight(Vector2 point, int viewerTeam)
        {
            if (Nav == null || !Nav.IsLoaded) return true;
            if (Rounds.IsCaptureZoneActive
                && Vector2.DistanceSquared(point, Rounds.ZoneCenter) <= Rounds.ZoneRadius * Rounds.ZoneRadius)
                return true;
            if (Rounds.Enabled && (viewerTeam == 0 || viewerTeam == 1)
                && Vector2.DistanceSquared(point, Rounds.SpawnOf(viewerTeam)) <= RoundState.BaseShopRadius * RoundState.BaseShopRadius)
                return true;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!u.IsAlive || u.Team != viewerTeam || u.IsHiddenByItem) continue;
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

        /// <summary>True if any living allied Sentry ward or true-sight reveal exposes <paramref name="target"/> to <paramref name="viewerTeam"/>.</summary>
        public bool HasTrueSight(Unit target, int viewerTeam)
        {
            if (target == null) return false;
            if (HasTeamTargetReveal(target, viewerTeam)) return true;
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
            bool selfRevealed = target.RevealsOwnerToEnemies || HasTeamTargetReveal(target, viewerTeam);
            bool fogBypass = selfRevealed || (target.Kind != UnitKind.Ward
                && !(target.Kind == UnitKind.Master && target.MasterState != MasterState.Active && target.MasterState != MasterState.LenLastStand)
                && HasTeamEnemyFogVision(viewerTeam));
            if (!fogBypass && !HasTeamSight(target.Position, viewerTeam)) return false;
            return selfRevealed || !target.IsInvisible || HasTrueSight(target, viewerTeam);
        }

        float SharedCooldownRemaining(Unit hero, ItemId id)
        {
            string group = ItemCatalog.SharedCooldownGroup(id);
            float max = 0f;
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                var slot = hero.inventory[s];
                if (slot.IsEmpty) continue;
                if ((slot.Id == id || (group != null && ItemCatalog.SharedCooldownGroup(slot.Id) == group))
                    && slot.CooldownRemaining > max)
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
                hero.inventory[slot].RefundRemaining = 0f; hero.inventory[slot].RefundCharges = 0;
            }

            if (cd <= 0f) return;
            string group = ItemCatalog.SharedCooldownGroup(id);
            for (int s = 0; s < hero.inventory.Length; s++)
            {
                if (s == slot || hero.inventory[s].IsEmpty) continue;
                if (hero.inventory[s].Id == id || (group != null && ItemCatalog.SharedCooldownGroup(hero.inventory[s].Id) == group))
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
                hero.inventory[slot].Charges = (ushort)charges;
                hero.inventory[slot].RefundRemaining = 0f; hero.inventory[slot].RefundCharges = 0;
                StartItemCooldown(hero, slot, id, cd);
            }
        }

        public const float ItemCastTurnToleranceCos = 0.98f;

        public bool UseItem(Unit unit, int slot, Vector2 point = default, int targetUnitId = -1)
        {
            if (Paused || Rounds.InBuyPhase) return false;
            if (unit == null || unit.Kind != UnitKind.Hero || !unit.IsAlive || unit.IsStunned
                || unit.IsSilenced || unit.IsComboProtected
                || unit.HasActionBlocker || unit.HasOrderBlockingAbility
                || VanishStepModifier.Of(unit) != null)
                return false;
            if (slot < 0 || slot >= ItemCatalog.MainSlotCount) return false;
            var item = unit.inventory[slot];
            if (item.IsEmpty || !ItemCatalog.IsActive(item.Id) || !item.IsReady) return false;

            var master = GetMaster(unit);
            bool upgradedIlya = master?.Loadout == Loadouts.Ilyasviel && master.MasterUpgraded;
            if (ItemCatalog.IsImmediate(item.Id, upgradedIlya))
                return ExecuteImmediateItem(unit, slot, item.Id, point, upgradedIlya);

            if (unit.Casting != null || unit.Dash != null || unit.LockRemaining > 0f)
                return false;
            if (!TryGetItemCastDirection(unit, item.Id, point, targetUnitId, out var dir, out bool needsTurn, out bool outOfRange))
                return false;

            if (outOfRange)
            {
                var target = GetUnit(targetUnitId);
                if (target == null) return false;
                if (IssueMove(unit, target.Position) && unit.MoveTarget.HasValue)
                {
                    unit.PendingItemSlot = slot;
                    unit.PendingItemId = item.Id;
                    unit.PendingItemPoint = point;
                    unit.PendingItemTargetId = targetUnitId;
                    return true;
                }
                return false;
            }

            unit.MoveTarget = null;
            unit.AttackWardId = -1;
            unit.AttackSwingRemaining = 0f;
            unit.ClearPendingCast();

            if (needsTurn)
            {
                Face(unit, dir, instant: false);
                unit.PendingItemSlot = slot;
                unit.PendingItemId = item.Id;
                unit.PendingItemPoint = point;
                unit.PendingItemTargetId = targetUnitId;
                return true;
            }

            unit.ClearPendingItem();
            if (dir != default) Face(unit, dir, instant: false);
            return ExecuteNonImmediateItem(unit, slot, item.Id, point, targetUnitId, upgradedIlya);
        }

        bool ExecuteImmediateItem(Unit unit, int slot, ItemId id, Vector2 point, bool upgradedIlya)
        {
            switch (id)
            {
                case ItemId.ZelretchSword:
                    BreakInvisForItem(unit);
                    ExecuteZelretchSword(unit, slot);
                    return true;
                case ItemId.HolyGrailAntiStun:
                    BreakInvisForItem(unit);
                    ExecuteAntiStun(unit, slot);
                    return true;
                case ItemId.GuardCharm:
                    BreakInvisForItem(unit);
                    ExecuteGuardCharm(unit, slot);
                    return true;
                case ItemId.VanishStep:
                    if (unit.IsComboAnchored || unit.Casting?.IsCombo == true) return false;
                    BreakInvisForItem(unit);
                    ExecuteVanishStep(unit, slot, point, upgradedIlya);
                    return true;
                case ItemId.TohsakaTokiomi:
                case ItemId.Bat:
                case ItemId.Kawarimi:
                    BreakInvisForItem(unit);
                    ExecuteReactionCharmCast(unit, slot, id);
                    return true;
                case ItemId.DanteClock:
                    BreakInvisForItem(unit);
                    ExecuteDanteClock(unit, slot);
                    return true;
                case ItemId.TeterivBeer:
                    BreakInvisForItem(unit);
                    ExecuteTeterivBeer(unit, slot);
                    return true;
                default:
                    return false;
            }
        }

        bool ExecuteNonImmediateItem(Unit unit, int slot, ItemId id, Vector2 point, int targetUnitId, bool upgradedIlya)
        {
            switch (id)
            {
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
                case ItemId.VanishStep:
                    if (unit.IsComboAnchored || unit.Casting?.IsCombo == true) return false;
                    BreakInvisForItem(unit);
                    ExecuteVanishStep(unit, slot, point, upgradedIlya);
                    return true;
                case ItemId.WardObserver:
                case ItemId.WardSentry:
                    BreakInvisForItem(unit);
                    ExecutePlantWard(unit, slot, id, point);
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
                if (a is IChargeAbility charged)
                    refreshed += charged.RefillCharges(hero);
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

        void ExecuteTeterivBeer(Unit hero, int slot)
        {
            float duration = ItemCatalog.TeterivBeerDuration;
            float healPerSec = duration > 0f ? ItemCatalog.TeterivBeerHealTotal / duration : 0f;
            if (IsAuthority && duration > 0f)
            {
                hero.modifiers.RemoveAll(m => m is TeterivBeerModifier);
                hero.modifiers.Add(new TeterivBeerModifier
                {
                    Parent = hero,
                    Caster = hero,
                    Remaining = duration,
                    TotalDuration = duration,
                    HealPerSecond = healPerSec,
                });
            }
            ConsumeItemCharge(hero, slot, ItemId.TeterivBeer, ItemCatalog.TeterivBeerCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.TeterivBeer);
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

        float EstimateItemProjectileHitDamage(Unit source, Projectile p, Unit target)
        {
            if (p.SourceItem != ItemId.PigBrick && p.SourceItem != ItemId.PigBrickPoint) return 0f;
            var attacker = EffectiveProjectileAttacker(p, source);
            return EstimateHitDamage(attacker, target, ItemCatalog.PigBrickDamage, magical: true);
        }

        void OnItemProjectileHit(Unit source, Projectile p, Unit target)
        {
            if (p.SourceItem != ItemId.PigBrick && p.SourceItem != ItemId.PigBrickPoint) return;
            var attacker = EffectiveProjectileAttacker(p, source);
            EmitEvent(target.Id, SimEventKind.ItemEffect, (int)ItemId.PigBrick, position: target.Position);
            bool direct = p.Params.DirectOnly;
            var prevSource = activeDamageSource;
            activeDamageSource = DamageSourceKind.Item;
            activeDamageAbilityCode = -(int)p.SourceItem - 2;
            try { ApplyMagicalDamage(attacker, target, ItemCatalog.PigBrickDamage, isDirect: direct); }
            finally { activeDamageAbilityCode = int.MinValue; activeDamageSource = prevSource; }
            if (!target.IsAlive || !target.IsTargetable) return;
            ApplyModifier<StunModifier>(target, attacker, ItemCatalog.PigBrickStunDuration, isDirect: direct);
            ApplyKnockback(target, attacker, p.Direction, ItemCatalog.PigBrickKnockbackDistance, ItemCatalog.PigBrickKnockbackDuration, isDirect: direct);
        }

        bool OnItemProjectileParried(Unit source, Projectile p, Unit parrier) =>
            p.SourceItem == ItemId.FatePig;

        void OnItemProjectileFinish(Unit source, Projectile p, ProjectileEnd reason)
        {
            if (p.SourceItem != ItemId.FatePig || reason == ProjectileEnd.Manual) return;
            float charge = p.Duration > 0f ? Math.Clamp(p.Elapsed / p.Duration, 0f, 1f) : 1f;
            float radius = ItemCatalog.FatePigMaxRadius * charge;
            if (radius <= 0f) return;

            var attacker = EffectiveProjectileAttacker(p, source);
            EmitEvent(attacker?.Id ?? 0, SimEventKind.ItemEffect, (int)ItemId.FatePig, position: p.Position);

            float maxDmg = ItemCatalog.FatePigMaxDamage * charge;
            float maxStun = ItemCatalog.FatePigMaxStun * charge;
            float r2 = radius * radius;
            var prevSource = activeDamageSource;
            activeDamageSource = DamageSourceKind.Item;
            activeDamageAbilityCode = -(int)ItemId.FatePig - 2;
            try
            {
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (!u.IsTargetable || u.IsProtected || u.IsComboProtected || u.IsDirectOnly) continue;
                    var uPos = attacker != null && !p.Parried && u.Team != attacker.Team ? SeenPosition(attacker, u) : u.Position;
                    float d2 = Vector2.DistanceSquared(uPos, p.Position);
                    if (d2 > r2) continue;
                    float falloff = Math.Max(0f, 1f - MathF.Sqrt(d2) / radius);
                    if (falloff <= 0f) continue;
                    ApplyMagicalDamage(attacker, u, maxDmg * falloff);
                    float stun = maxStun * falloff;
                    if (stun > 0f && u.IsAlive && u.IsTargetable)
                        ApplyModifier<StunModifier>(u, attacker, stun);
                }
            }
            finally
            {
                activeDamageAbilityCode = int.MinValue;
                activeDamageSource = prevSource;
            }
        }

        // ── Guard Charm (items/guard_charm.lua) ──────────────────────────────

        void ExecuteGuardCharm(Unit hero, int slot)
        {
            int lvl = BoostDefenseLevel(hero, ItemCatalog.GuardCharmLevel);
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

            if (hero.Casting != null) CancelCast(hero, startCooldown: true);
            if (hero.Dash != null) EndDash(hero, DashEnd.Interrupted);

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
                hero.ClearPendingItem();
                hero.ClearPendingCast();
            }
        }

        internal void ActivateVanishHide(Unit hero, VanishStepModifier vanish)
        {
            vanish.Hidden = true;
            vanish.Remaining = vanish.HideDuration;
            if (!hero.IsAlive) return;
            if (hero.Casting != null && !hero.Casting.IsCombo) CancelCast(hero, startCooldown: true);
            if (hero.Dash != null) EndDash(hero, DashEnd.Interrupted);
            hero.MoveTarget = null;
            hero.AttackWardId = -1;
            hero.AttackSwingRemaining = 0f;
            hero.ClearPendingItem();
            hero.ClearPendingCast();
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
                    if (attacker == null || !attacker.IsAlive || attacker.Team == parent.Team || attacker.IsComboProtected || !IsVisibleToTeam(attacker, parent.Team)) return;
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
                var rewindRes = FindRewindableResource(hero);
                hero.modifiers.Add(new DanteClockModifier
                {
                    Parent = hero,
                    Caster = hero,
                    Remaining = duration,
                    TotalDuration = duration,
                    SavedHealth = hero.Health,
                    SavedZenitsuCharge = rewindRes != null ? rewindRes.CaptureClockResource() : -1f,
                });
            }
            StartItemCooldown(hero, slot, ItemId.DanteClock, ItemCatalog.DanteClockCooldown);
            EmitEvent(hero.Id, SimEventKind.ItemUse, (int)ItemId.DanteClock);
        }

        static IRewindableResourceAbility FindRewindableResource(Unit unit)
        {
            if (unit == null) return null;
            for (int i = 0; i < unit.abilities.Count; i++)
                if (unit.abilities[i] is IRewindableResourceAbility r) return r;
            return null;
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
                hero.ClearPendingItem();
                hero.ClearPendingCast();
            }
            hero.Health = Math.Clamp(dante.SavedHealth, 1f, hero.MaxHealth);
            if (dante.SavedZenitsuCharge >= 0f)
                FindRewindableResource(hero)?.RestoreClockResource(dante.SavedZenitsuCharge);
            EmitEvent(hero.Id, SimEventKind.ItemEffect, (int)ItemId.DanteClock, position: hero.Position);
        }

        // ── Kiritsugu Black Market Auction (black_market.lua) ────────────────

        bool IsUpgradedKiritsuguOwner(Unit hero) =>
            hero != null && hero.Kind == UnitKind.Hero
            && GetMaster(hero) is Unit m && m.Loadout == Loadouts.Kiritsugu && m.MasterUpgraded;

        public void StartBlackMarketAuction()
        {
            if (!IsAuthority || !Rounds.Enabled) return;
            ResolveBlackMarketAuction();
            Rounds.BlackMarket.RollNewAuction();
        }

        void StepBlackMarket(float globalDt)
        {
            var bm = Rounds.BlackMarket;
            if (!bm.Open || bm.Frozen) return;
            bm.Remaining = Math.Max(0f, bm.Remaining - globalDt);
            if (bm.Remaining <= Epsilon)
                ResolveBlackMarketAuction();
        }

        static bool CanReceiveItem(Unit hero, ItemId id)
        {
            if (hero == null || hero.Kind != UnitKind.Hero || id == ItemId.None) return false;
            if (ItemCatalog.IsStackable(id))
            {
                ushort maxStack = ItemCatalog.MaxStackCharges(id);
                ushort add = ItemCatalog.InitialCharges(id);
                for (int s = 0; s < hero.inventory.Length; s++)
                    if (hero.inventory[s].Id == id && hero.inventory[s].Charges + add <= maxStack)
                        return true;
            }
            return hero.FindOpenSlot(includeStash: true) >= 0;
        }

        public bool PlaceBlackMarketBid(Unit hero, int lotIndex, int amount)
        {
            var bm = Rounds.BlackMarket;
            if (!IsAuthority || !bm.Open || lotIndex < 0 || lotIndex >= bm.Lots.Count) return false;
            if (!IsUpgradedKiritsuguOwner(hero)) return false;

            var lot = bm.Lots[lotIndex];
            if (lot.Item == ItemId.BlackMarketGuard ? hero.HasBlackMarketGuard : !CanReceiveItem(hero, lot.Item))
                return false;
            int minimum = lot.LeaderUnitId < 0 ? lot.StartPrice : lot.Price + BlackMarketState.BidStep;
            if (amount < minimum || (amount - lot.StartPrice) % BlackMarketState.BidStep != 0) return false;

            int reserved = lot.LeaderUnitId == hero.Id ? lot.Price : 0;
            if (hero.Gold < amount - reserved) return false;

            RefundBlackMarketLot(lot);
            hero.Gold -= amount;
            lot.LeaderUnitId = hero.Id;
            lot.Price = amount;
            bm.SetLot(lotIndex, lot);
            return true;
        }

        public void ResolveBlackMarketAuction()
        {
            var bm = Rounds.BlackMarket;
            if (!IsAuthority || !bm.Open) return;
            bm.Open = false;
            bm.Remaining = 0f;
            for (int i = 0; i < bm.Lots.Count; i++)
            {
                var lot = bm.Lots[i];
                if (lot.LeaderUnitId < 0) continue;
                var hero = GetUnit(lot.LeaderUnitId);
                if (GiveBlackMarketLot(hero, lot.Item))
                {
                    lot.Sold = true;
                }
                else
                {
                    RefundBlackMarketLot(lot);
                    lot.LeaderUnitId = -1;
                }
                bm.SetLot(i, lot);
            }
        }

        public bool GiveBlackMarketLot(Unit hero, ItemId item)
        {
            if (!IsAuthority || hero == null || hero.Kind != UnitKind.Hero || !BlackMarketState.IsLotItem(item))
                return false;
            if (item == ItemId.BlackMarketGuard)
            {
                if (hero.HasBlackMarketGuard) return false;
                hero.modifiers.Add(new BlackMarketGuardModifier { Parent = hero, Caster = hero, Remaining = 1f });
                return true;
            }
            return TryAddItem(hero, item, preferMain: true);
        }

        void RefundBlackMarketLot(BlackMarketLot lot)
        {
            if (lot.LeaderUnitId >= 0 && GetUnit(lot.LeaderUnitId) is Unit prev && prev.Kind == UnitKind.Hero)
                prev.Gold += lot.Price;
        }
    }
}
