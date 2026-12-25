using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum ShiroRoute : byte
    {
        None = 0,
        Fate = 1,
        Ubw = 2,
        HeavensFeel = 3,
    }

    /// <summary>
    /// Tracks Master Shirou's 7-stage evolution and chosen route (Fate / UBW / Heaven's Feel)
    /// on both Hero (stats, MR, CD, damage/defense/regen, HUD display) and Master (CD scaling only, hidden from HUD).
    /// Permanent and undispellable.
    /// </summary>
    public sealed class ShiroEvolutionModifier : Modifier
    {
        public byte StagesMask { get; internal set; } = 1;
        public int TotalManaSpent { get; internal set; }
        public bool ForMaster { get; internal set; }
        public bool MasterUpgraded { get; internal set; }
        public ShiroRoute Route { get; internal set; }

        public override bool SurvivesDeath => true;
        public override bool InfiniteDuration => true;

        public bool HasStage(int stage) => stage >= 1 && stage <= 7 && (StagesMask & (1 << (stage - 1))) != 0;
        public bool HasAllStages => (StagesMask & 0x7F) == 0x7F;

        public int HighestStage
        {
            get
            {
                for (int s = 7; s >= 1; s--)
                    if (HasStage(s)) return s;
                return 1;
            }
        }

        public float DebuffPercent => HasStage(6) ? 0f : HasStage(2) ? 10f : 20f;
        public float BuffStatsPercent => HasStage(3) ? 10f : 0f;
        public float BuffMagicResistPercent => HasStage(4) ? 10f : 0f;
        public float BuffCooldownReductionPercent => HasStage(6) ? 10f : 0f;
        public bool HasMaxSealPenalty => !MasterUpgraded;
        bool HasRoute => ShiroEvolution.RoutesEnabled && Route != ShiroRoute.None && HasStage(4);

        public float RouteStatsPercent => !HasRoute ? 0f : Route switch
        {
            ShiroRoute.Ubw => ShiroEvolution.RouteFloat("ubw_stats_pct", 5f),
            ShiroRoute.HeavensFeel => HasStage(7)
                ? ShiroEvolution.RouteFloat("hf_stats_stage7_pct", 30f)
                : ShiroEvolution.RouteFloat("hf_stats_pct", 20f),
            _ => 0f,
        };

        public float RouteMagicResistPercent => !HasRoute ? 0f : Route switch
        {
            ShiroRoute.Fate => ShiroEvolution.RouteFloat("fate_mr_pct", 10f),
            ShiroRoute.HeavensFeel => -ShiroEvolution.RouteFloat("hf_mr_penalty_pct", 20f),
            _ => 0f,
        };

        public float RouteCooldownDeltaPercent => !HasRoute ? 0f : Route switch
        {
            ShiroRoute.Fate => ShiroEvolution.RouteFloat("fate_cd_penalty_pct", 10f),
            ShiroRoute.Ubw => -ShiroEvolution.RouteFloat("ubw_cdr_pct", 10f),
            _ => 0f,
        };

        public float RouteAvalonRegenPerSec => !HasRoute || Route != ShiroRoute.Fate ? 0f : (HasStage(7)
            ? ShiroEvolution.RouteFloat("fate_regen_stage7_hps", 28f)
            : ShiroEvolution.RouteFloat("fate_regen_hps", 18f));

        public override float AllStatsPercent => ForMaster ? 0f : BuffStatsPercent - DebuffPercent + RouteStatsPercent;
        public override float MagicResistanceBonus => ForMaster ? 0f : (BuffMagicResistPercent - DebuffPercent + RouteMagicResistPercent) / 100f;
        public override float CooldownPercent => DebuffPercent - BuffCooldownReductionPercent + (ForMaster ? 0f : RouteCooldownDeltaPercent);

        public override float OutgoingDamagePercent => ForMaster || !HasRoute ? 0f : Route switch
        {
            ShiroRoute.Fate => ShiroEvolution.RouteFloat("fate_outgoing_dmg_pct", -12f),
            ShiroRoute.HeavensFeel => ShiroEvolution.RouteFloat("hf_outgoing_dmg_pct", 15f),
            _ => 0f,
        };

        public override float IncomingDamageReductionPercent => ForMaster || !HasRoute || Route != ShiroRoute.Fate ? 0f : (HasStage(7)
            ? ShiroEvolution.RouteFloat("fate_dr_stage7_pct", 15f)
            : ShiroEvolution.RouteFloat("fate_dr_pct", 10f));

        public override float IncomingDamageAmpPercent => ForMaster || !HasRoute ? 0f : Route switch
        {
            ShiroRoute.Ubw => ShiroEvolution.RouteFloat("ubw_incoming_amp_pct", 10f),
            ShiroRoute.HeavensFeel => ShiroEvolution.RouteFloat("hf_incoming_amp_pct", 18f),
            _ => 0f,
        };

        public override float MoveSpeedPercent => ForMaster || !HasRoute || Route != ShiroRoute.HeavensFeel
            ? 0f : ShiroEvolution.RouteFloat("hf_move_speed_pct", 8f);

        public override float IncomingHealingReductionPercent => ForMaster || !HasRoute || Route != ShiroRoute.HeavensFeel
            ? 0f : ShiroEvolution.RouteFloat("hf_heal_reduction_pct", 25f);

        public static ShiroEvolutionModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is ShiroEvolutionModifier m) return m;
            return null;
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(StagesMask);
            w.Write(TotalManaSpent);
            w.Write(ForMaster);
            w.Write(MasterUpgraded);
            w.Write((byte)Route);
        }

        internal override void Read(BinaryReader r)
        {
            StagesMask = r.ReadByte();
            TotalManaSpent = r.ReadInt32();
            ForMaster = r.ReadBoolean();
            MasterUpgraded = r.ReadBoolean();
            byte route = r.ReadByte();
            if (StagesMask == 0 || (StagesMask & ~0x7F) != 0 || TotalManaSpent < 0 || TotalManaSpent > 100000
                || route > (byte)ShiroRoute.HeavensFeel)
                throw new InvalidDataException("Bad Shiro evolution modifier.");
            Route = (ShiroRoute)route;
        }
    }

    /// <summary>
    /// Upgraded Stage 5+ self/ally-cast F buff on a Hero: 25 s orbiting sword shield (2/4 swords, +1 every 3 s)
    /// that automatically launches swords to clash with incoming enemy dashes and projectiles.
    /// </summary>
    public sealed class ShiroSwordOrbitModifier : Modifier
    {
        public const float OrbitRadius = 165f;
        public const float OrbitAngularSpeed = 1.9f;

        public byte Swords { get; internal set; }
        public byte MaxSwords { get; internal set; }
        public byte ActiveSlotMask { get; internal set; }
        public byte SwordLevel { get; internal set; } = 1;
        public float OrbitAngle { get; internal set; }
        public float RegenTimer { get; internal set; }
        public float RegenInterval { get; internal set; } = 5f;
        public float TotalDuration { get; internal set; } = 12f;
        public int MasterUnitId { get; internal set; } = -1;

        public override bool CanDispel(bool strong, bool buffs, bool debuffs) => buffs && strong;

        public override bool TryGetOverheadBadge(out string prefix, out int count, out int max)
        {
            if (MaxSwords == 0) { prefix = null; count = max = 0; return false; }
            prefix = "МЕЧИ";
            count = Swords;
            max = MaxSwords;
            return true;
        }

        public float SlotAngle(int slotIndex) =>
            OrbitAngle + slotIndex * (MathF.PI * 2f / Math.Max(1, (int)MaxSwords));

        public Vector2 SlotPosition(Vector2 heroPos, int slotIndex)
        {
            float a = SlotAngle(slotIndex);
            return heroPos + new Vector2(MathF.Cos(a), MathF.Sin(a)) * OrbitRadius;
        }

        internal void InitSlots(byte maxSwords)
        {
            MaxSwords = maxSwords;
            Swords = maxSwords;
            ActiveSlotMask = (byte)((1 << Math.Min(8, (int)maxSwords)) - 1);
        }

        internal bool ConsumeClosestSlot(Vector2 heroPos, Vector2 threatPos, out Vector2 origin)
        {
            int bestSlot = -1;
            float bestDistSq = float.MaxValue;
            Vector2 bestPos = heroPos;
            for (int k = 0; k < MaxSwords; k++)
            {
                if ((ActiveSlotMask & (1 << k)) == 0) continue;
                var p = SlotPosition(heroPos, k);
                float d2 = Vector2.DistanceSquared(p, threatPos);
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestSlot = k;
                    bestPos = p;
                }
            }
            if (bestSlot < 0)
            {
                origin = heroPos;
                return false;
            }
            ActiveSlotMask &= (byte)~(1 << bestSlot);
            Swords = CountMaskBits(ActiveSlotMask, MaxSwords);
            origin = bestPos;
            return true;
        }

        static byte CountMaskBits(byte mask, byte maxSwords)
        {
            byte c = 0;
            for (int k = 0; k < maxSwords; k++)
                if ((mask & (1 << k)) != 0) c++;
            return c;
        }

        public static ShiroSwordOrbitModifier Of(Unit unit)
        {
            if (unit != null)
                for (int i = 0; i < unit.modifiers.Count; i++)
                    if (unit.modifiers[i] is ShiroSwordOrbitModifier m) return m;
            return null;
        }

        internal override bool StepModifier(Simulation sim, Unit unit, float dt, ref bool syncTime)
        {
            const float TwoPi = MathF.PI * 2f;
            OrbitAngle += OrbitAngularSpeed * dt;
            if (OrbitAngle >= TwoPi) OrbitAngle -= TwoPi;

            if (Swords < MaxSwords && RegenInterval > 0f)
            {
                RegenTimer -= dt;
                while (Swords < MaxSwords && RegenTimer <= 1e-4f)
                {
                    for (int k = 0; k < MaxSwords; k++)
                    {
                        if ((ActiveSlotMask & (1 << k)) == 0)
                        {
                            ActiveSlotMask |= (byte)(1 << k);
                            break;
                        }
                    }
                    Swords = CountMaskBits(ActiveSlotMask, MaxSwords);
                    RegenTimer += RegenInterval;
                }
            }
            else
            {
                RegenTimer = RegenInterval;
            }
            return base.StepModifier(sim, unit, dt, ref syncTime);
        }

        internal override void Write(BinaryWriter w)
        {
            w.Write(Swords);
            w.Write(MaxSwords);
            w.Write(ActiveSlotMask);
            w.Write(SwordLevel);
            w.Write(OrbitAngle);
            w.Write(RegenTimer);
            w.Write(RegenInterval);
            w.Write(TotalDuration);
            w.Write(MasterUnitId);
        }

        internal override void Read(BinaryReader r)
        {
            Swords = r.ReadByte();
            MaxSwords = r.ReadByte();
            ActiveSlotMask = r.ReadByte();
            SwordLevel = r.ReadByte();
            OrbitAngle = r.ReadSingle();
            RegenTimer = r.ReadSingle();
            RegenInterval = r.ReadSingle();
            TotalDuration = r.ReadSingle();
            MasterUnitId = r.ReadInt32();
            if (MaxSwords < 1 || MaxSwords > 8 || Swords > MaxSwords || SwordLevel < 1 || SwordLevel > 6
                || !float.IsFinite(OrbitAngle) || !float.IsFinite(RegenTimer)
                || !(RegenInterval > 0f && RegenInterval <= 60f)
                || !(TotalDuration > 0f && TotalDuration <= 120f) || MasterUnitId < -1)
                throw new InvalidDataException("Bad Shiro sword orbit modifier.");
        }
    }

    /// <summary>Shared stage progression logic for Master Shirou's 7-stage passive.</summary>
    public static class ShiroEvolution
    {
        // Route system (Fate / UBW / Heaven's Feel + Caliburn / Avalon / Nine Lives / Azoth) temporarily disabled
        // and kept intact in codebase + FBX/shaders for future return. Flip to true & uncomment HUD/Codex hooks to restore.
        public static readonly bool RoutesEnabled = false;

        public static int Stage4SpentThreshold =>
            HeroData.HasAbility(ShiroProjection.PassiveName)
                ? Math.Max(1, (int)Kv1.Float(Kv1.Block(HeroData.Ability(ShiroProjection.PassiveName), "AbilityValues"), "stage4_spent_seals", 20f))
                : 20;

        public static int StageDiscountPercent =>
            HeroData.HasAbility(ShiroProjection.PassiveName)
                ? Math.Clamp((int)Kv1.Float(Kv1.Block(HeroData.Ability(ShiroProjection.PassiveName), "AbilityValues"), "stage_projection_discount_pct", 5f), 0, 90)
                : 5;

        public static int Stage5DiscountPercent =>
            HeroData.HasAbility(ShiroProjection.PassiveName)
                ? Math.Clamp((int)Kv1.Float(Kv1.Block(HeroData.Ability(ShiroProjection.PassiveName), "AbilityValues"), "stage5_projection_discount_pct", 25f), 0, 90)
                : 25;

        public static float RouteFloat(string key, float fallback) =>
            HeroData.HasAbility(ShiroProjection.PassiveName)
                ? Kv1.Float(Kv1.Block(HeroData.Ability(ShiroProjection.PassiveName), "AbilityValues"), key, fallback)
                : fallback;

        public static ShiroRoute ActiveRoute(Unit master) =>
            RoutesEnabled ? (ShiroSwordBarrage.Of(master)?.SelectedRoute ?? ShiroRoute.None) : ShiroRoute.None;

        public static int StageCount(Unit master)
        {
            byte mask = ComputeStagesMask(master);
            int count = 0;
            for (int i = 0; i < 7; i++)
                if ((mask & (1 << i)) != 0) count++;
            return count;
        }

        public static int TotalManaSpent(Unit master) => MasterCoreAbility.Of(master)?.TotalManaSpent ?? 0;

        public static byte ComputeStagesMask(Unit master)
        {
            if (master == null || master.Loadout != Loadouts.Shiro) return 0;
            byte mask = 1 << 0; // Stage 1: always open at start
            int maxSeals = master.MasterMaxMana;
            if (maxSeals < 3) return mask;
            mask |= 1 << 1; // Stage 2: 3 max seals
            mask |= 1 << 2; // Stage 3: 3 max seals (requires Stage 2)
            if (TotalManaSpent(master) < Stage4SpentThreshold) return mask;
            mask |= 1 << 3; // Stage 4: 20 seals spent (requires Stage 3)
            if (maxSeals < 4) return mask;
            mask |= 1 << 4; // Stage 5: 4 max seals (requires Stage 4)
            if (maxSeals < 5) return mask;
            mask |= 1 << 5; // Stage 6: 5 max seals (requires Stage 5)
            if (master.MasterUpgraded)
                mask |= 1 << 6; // Stage 7: Master Upgrade (requires Stage 6)
            return mask;
        }

        public static bool HasStage(Unit master, int stage) =>
            stage >= 1 && stage <= 7 && (ComputeStagesMask(master) & (1 << (stage - 1))) != 0;

        public static bool HasAllStages(Unit master) => (ComputeStagesMask(master) & 0x7F) == 0x7F;

        /// <summary>True once projected swords replace the LVL 1 pipe (Stage 4+).</summary>
        public static bool UsesSwords(Unit master) => HasStage(master, 4);

        public static int SwordCount(Unit master)
        {
            if (HasStage(master, 7)) return 4;
            if (HasStage(master, 6)) return 3;
            if (HasStage(master, 5)) return 2;
            return 1;
        }

        public static void Sync(Simulation sim, Unit master)
        {
            if (sim == null || master == null || master.Kind != UnitKind.Master) return;
            var hero = sim.GetHero(master);
            if (master.Loadout != Loadouts.Shiro)
            {
                if (sim.IsAuthority)
                {
                    master.modifiers.RemoveAll(m => m is ShiroEvolutionModifier);
                    hero?.modifiers.RemoveAll(m => m is ShiroEvolutionModifier);
                }
                return;
            }

            // Solo training mode (UniversalShop) unlocks all 7 stages automatically.
            if (sim.Rounds.UniversalShop)
            {
                if (sim.IsAuthority)
                {
                    bool upgradedNow = !master.MasterUpgraded;
                    master.MasterUpgraded = true;
                    if (MasterCoreAbility.Of(master) is MasterCoreAbility core && core.TotalManaSpent < Stage4SpentThreshold)
                        core.TotalManaSpent = Stage4SpentThreshold;
                    bool raisedMax = master.MasterMaxMana < 6;
                    if (raisedMax)
                    {
                        master.MasterMaxMana = 6;
                        master.MasterMana = 6;
                    }
                    else if (upgradedNow)
                    {
                        master.MasterMana = Math.Max(master.MasterMana, master.MasterMaxMana);
                    }
                    if ((upgradedNow || raisedMax) && ShiroProjection.Of(master) is ShiroProjection sp)
                        sp.GrantSoloFreeProjections();
                }
            }
            else
            {
                int roundNum = sim.Rounds.Enabled ? Math.Max(1, sim.Rounds.RoundNumber) : 1;
                int expectedMax = MasterCore.MaxManaForRound(Loadouts.Shiro, roundNum, master.MasterUpgraded);
                if (sim.Rounds.Enabled)
                {
                    if (master.MasterMaxMana != expectedMax)
                    {
                        master.MasterMaxMana = expectedMax;
                        if (master.MasterMana > master.MasterMaxMana) master.MasterMana = master.MasterMaxMana;
                    }
                }
                else
                {
                    if (master.MasterUpgraded && master.MasterMaxMana < expectedMax)
                        master.MasterMaxMana = expectedMax;
                    if (HasStage(master, 7) && master.MasterMaxMana < 6)
                        master.MasterMaxMana = 6;
                }
            }

            if (!sim.IsAuthority) return;
            byte mask = ComputeStagesMask(master);
            int spent = TotalManaSpent(master);
            bool upgraded = master.MasterUpgraded;
            var route = ActiveRoute(master);
            SyncModifier(master, master, mask, spent, forMaster: true, masterUpgraded: upgraded, route: route);
            if (hero != null) SyncModifier(hero, master, mask, spent, forMaster: false, masterUpgraded: upgraded, route: route);
        }

        static void SyncModifier(Unit target, Unit caster, byte mask, int spent, bool forMaster, bool masterUpgraded, ShiroRoute route)
        {
            var mod = ShiroEvolutionModifier.Of(target);
            if (mod == null)
            {
                mod = new ShiroEvolutionModifier
                {
                    Parent = target,
                    Caster = caster,
                    Remaining = 1f,
                    StagesMask = mask,
                    TotalManaSpent = spent,
                    ForMaster = forMaster,
                    MasterUpgraded = masterUpgraded,
                    Route = route,
                };
                target.modifiers.Add(mod);
                return;
            }
            mod.StagesMask = mask;
            mod.TotalManaSpent = spent;
            mod.ForMaster = forMaster;
            mod.MasterUpgraded = masterUpgraded;
            mod.Route = route;
            mod.Caster = caster;
        }
    }

    /// <summary>
    /// Shirou R (unlocked at Stage 1): Shiro's Projection — selects any game item (Base Shop,
    /// Black Market +75% gold cost, one-use base Zelretch Sword, or own hero Relic) and channels
    /// Command Seals at 1 s per seal (ceil(effectiveGold / 1000), priceless = 20000;
    /// -5%/stage discount stacking with Stage 5 -25%, plus +1 free projection/round up to 3 from Stage 3).
    /// Partial progress persists per item across casts, interrupts, and rounds.
    /// </summary>
    public sealed class ShiroProjection : MasterCastAbility, IItemProjectionAbility
    {
        public const string Name = "player_support_shiro_projection";
        public const string PassiveName = "player_support_shiro_passive";
        public const int CueMaskComplete = 0x100;

        readonly byte[] progress = new byte[(int)ItemCatalog.MaxItemId + 1];

        public float SecondsPerMana { get; set; } = 1f;
        public int GoldPerMana { get; set; } = 1000;
        public int PricelessGold { get; set; } = 20000;
        public int MaxFreeProjections { get; set; } = 3;
        public int BlackMarketCostBonusPercent { get; set; } = 75;

        public int FreeProjections { get; private set; }
        public ItemId ActiveItem { get; private set; }
        public byte ActivePlannedSeals { get; private set; }
        public byte ActiveInfusedSeals { get; private set; }
        public float ActiveCastDuration { get; private set; }

        public override bool RequiresHeroUnstunned => true;
        internal override bool CancelsOnMoveOrOtherCast => true;
        protected override float MinCastTime => Math.Max(0.1f, SecondsPerMana);

        public override float CastTimeFor(Unit caster) =>
            caster != null && caster.Casting == this && ActiveCastDuration > 0f ? ActiveCastDuration : SecondsPerMana;

        public override (int current, int max) SlotCounter(Unit caster) =>
            IsUnlocked(caster) && FreeProjections > 0 ? (FreeProjections, MaxFreeProjections) : (0, 0);

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null || caster.Kind != UnitKind.Master || caster.MasterMaxMana <= 0)
            {
                state = default;
                return false;
            }
            state = new ResourceBarState(ResourceBarStyle.Seals, caster.MasterMana, caster.MasterMana, caster.MasterMaxMana, stepTick: 1f);
            return true;
        }

        public static ShiroProjection FromData()
        {
            var block = HeroData.HasAbility(PassiveName) ? Kv1.Block(HeroData.Ability(PassiveName), "AbilityValues") : null;
            float secPerMana = block != null ? Kv1.Float(block, "seconds_per_mana", 1f) : 1f;
            int goldPerMana = block != null ? (int)Kv1.Float(block, "gold_per_mana", 1000f) : 1000;
            int pricelessGold = block != null ? (int)Kv1.Float(block, "priceless_gold", 20000f) : 20000;
            int maxFree = block != null ? (int)Kv1.Float(block, "max_free_projections", 3f) : 3;
            int bmBonus = block != null ? (int)Kv1.Float(block, "black_market_cost_bonus_pct", 75f) : 75;
            return new ShiroProjection
            {
                CastTime = secPerMana,
                Cooldown = 0f,
                SecondsPerMana = Math.Max(0.1f, secPerMana),
                GoldPerMana = Math.Max(1, goldPerMana),
                PricelessGold = Math.Max(1, pricelessGold),
                MaxFreeProjections = Math.Clamp(maxFree, 0, 255),
                BlackMarketCostBonusPercent = Math.Clamp(bmBonus, 0, 500),
            };
        }

        internal void GrantSoloFreeProjections() => FreeProjections = Math.Max(0, MaxFreeProjections);

        public static ShiroProjection Of(Unit master)
        {
            if (master != null)
                for (int i = 0; i < master.Abilities.Count; i++)
                    if (master.Abilities[i] is ShiroProjection p) return p;
            return null;
        }

        public static ItemId DecodeItem(float angle)
        {
            if (!float.IsFinite(angle)) return ItemId.None;
            int raw = (int)MathF.Round(angle);
            return raw >= 1 && raw <= (int)ItemCatalog.MaxItemId ? (ItemId)raw : ItemId.None;
        }

        public bool IsUnlocked(Unit caster) => ShiroEvolution.HasStage(caster, 1);

        public int DiscountPercent(Unit caster)
        {
            int stage = ShiroEvolution.StageCount(caster);
            if (stage <= 0) return 0;
            int ubwBonus = ShiroEvolution.ActiveRoute(caster) == ShiroRoute.Ubw && ShiroEvolution.HasStage(caster, 4)
                ? Math.Clamp((int)ShiroEvolution.RouteFloat("ubw_proj_discount_pct", 10f), 0, 50)
                : 0;
            int total = stage * ShiroEvolution.StageDiscountPercent
                + (ShiroEvolution.HasStage(caster, 5) ? ShiroEvolution.Stage5DiscountPercent : 0)
                + ubwBonus;
            return Math.Clamp(total, 0, 90);
        }

        public bool IsProjectableItem(Unit hero, ItemId item)
        {
            if (item == ItemId.None || (int)item > (int)ItemCatalog.MaxItemId) return false;
            if (ItemCatalog.IsProjectionForbidden(item)) return false;
            if (ItemCatalog.IsBaseShopItem(item)) return true;
            if (ItemCatalog.IsBlackMarketExclusive(item)) return true;
            for (int i = 0; i < ItemCatalog.ProjectionSpecialItems.Length; i++)
                if (ItemCatalog.ProjectionSpecialItems[i] == item) return true;
            if (ItemCatalog.IsRelic(item))
                return hero != null && item == ItemCatalog.RelicForHero(hero.Loadout);
            return false;
        }

        public int EffectiveGoldCost(ItemId item)
        {
            int gold = ItemCatalog.Cost(item);
            if (gold <= 0) gold = PricelessGold;
            if (ItemCatalog.IsBlackMarketExclusive(item) && BlackMarketCostBonusPercent > 0)
                gold = (int)MathF.Ceiling(gold * (100 + BlackMarketCostBonusPercent) / 100f - 1e-4f);
            return gold;
        }

        public int CostInSeals(ItemId item, Unit caster = null)
        {
            int gold = EffectiveGoldCost(item);
            int step = Math.Max(1, GoldPerMana);
            int baseCost = Math.Max(1, (gold + step - 1) / step);
            int discount = DiscountPercent(caster);
            if (discount <= 0) return baseCost;
            return Math.Max(1, (int)MathF.Ceiling(baseCost * (100 - discount) / 100f - 1e-4f));
        }

        public int GetProgress(ItemId item)
        {
            int idx = (int)item;
            return (uint)idx < (uint)progress.Length ? progress[idx] : 0;
        }

        public int PlannedSeals(Simulation sim, Unit caster, ItemId item)
        {
            if (caster == null || item == ItemId.None) return 0;
            int remaining = Math.Max(0, CostInSeals(item, caster) - GetProgress(item));
            if (remaining <= 0) return 0;
            int available = sim != null && sim.Wtf
                ? Math.Max(1, Math.Max(caster.MasterMana, caster.MasterMaxMana))
                : caster.MasterMana + FreeProjections;
            return Math.Min(remaining, available);
        }

        public float PlannedDuration(Simulation sim, Unit caster, ItemId item) =>
            PlannedSeals(sim, caster, item) * SecondsPerMana;

        public bool CanStartProjection(Simulation sim, Unit caster, ItemId item, out string rejectReason)
        {
            rejectReason = null;
            if (sim == null || caster == null || caster.Kind != UnitKind.Master)
            {
                rejectReason = "НЕДОСТУПНО";
                return false;
            }
            if (sim.IsSimulationPaused)
            {
                rejectReason = "ПАУЗА";
                return false;
            }
            if (!IsUnlocked(caster))
            {
                rejectReason = "НУЖЕН 1 ЭТАП";
                return false;
            }
            if (sim.Rounds.InBuyPhase || sim.Rounds.Duel.IsPreFight)
            {
                rejectReason = sim.Rounds.Duel.IsPreFight ? "ДО НАЧАЛА ДУЭЛИ" : "ФАЗА ПОКУПОК";
                return false;
            }
            if (sim.IsMasterAbilityLockedInDuel(caster, this))
            {
                rejectReason = sim.Rounds.TohnoMansionEvent.Active ? "ЗАБЛОКИРОВАНО (ПОМЕСТЬЕ)" : "ЗАБЛОКИРОВАНО (ДУЭЛЬ)";
                return false;
            }
            if (caster.MasterState == MasterState.Downed)
            {
                rejectReason = "МАСТЕР ПАЛ";
                return false;
            }
            if (sim.Rounds.Duel.IsClassicFighting && MasterCoreAbility.Of(caster) is MasterCoreAbility duelCore
                && duelCore.DuelLockoutRemaining > Simulation.Epsilon)
            {
                rejectReason = "КД СОЮЗНИКА";
                return false;
            }
            if (caster.IsStunned || caster.IsSilenced || caster.HasModifierActionBlocker)
            {
                rejectReason = "НЕДОСТУПНО";
                return false;
            }
            if (caster.Casting == this)
            {
                if (ActiveItem == item)
                {
                    rejectReason = "УЖЕ ПРОЕЦИРУЕТСЯ";
                    return false;
                }
            }
            else if (!Simulation.CanUnitAct(caster))
            {
                rejectReason = "МАСТЕР ЗАНЯТ";
                return false;
            }
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive)
            {
                rejectReason = "ГЕРОЙ ПОГИБ";
                return false;
            }
            if (hero.IsStunned)
            {
                rejectReason = "ГЕРОЙ ОГЛУШЁН";
                return false;
            }
            if (hero.AreMasterAbilitiesRevoked)
            {
                rejectReason = "ПЕЧАТИ БЛОКИРОВАНЫ";
                return false;
            }
            if (!IsReadyFor(sim, caster))
            {
                rejectReason = "ПЕРЕЗАРЯДКА";
                return false;
            }
            if (!IsProjectableItem(hero, item))
            {
                rejectReason = "НЕДОСТУПНО";
                return false;
            }
            if (ItemCatalog.IsBlackMarketExclusive(item) && !caster.MasterUpgraded)
            {
                rejectReason = "НУЖНО УЛУЧШЕНИЕ";
                return false;
            }
            if ((ItemCatalog.IsRelic(item) && hero.HasItem(item))
                || (item == ItemId.BlackMarketGuard && hero.HasBlackMarketGuard))
            {
                rejectReason = "УЖЕ ЕСТЬ";
                return false;
            }
            int cost = CostInSeals(item, caster);
            int planned = PlannedSeals(sim, caster, item);
            if (planned <= 0)
            {
                // Already met discounted cost (e.g. Stage 5 discount lowered cost below saved progress): allow 1-tick free finish if space exists.
                if (GetProgress(item) >= cost)
                {
                    if (!sim.CanReceiveItem(hero, item, projected: true))
                    {
                        rejectReason = "ИНВЕНТАРЬ ПОЛОН";
                        return false;
                    }
                    return true;
                }
                rejectReason = "НЕТ ПЕЧАТЕЙ";
                return false;
            }
            if (GetProgress(item) + planned >= cost && !sim.CanReceiveItem(hero, item, projected: true))
            {
                rejectReason = "ИНВЕНТАРЬ ПОЛОН";
                return false;
            }
            return true;
        }

        protected override bool ExtraCanCast(Simulation sim, Unit caster, Unit hero) =>
            IsUnlocked(caster) && (sim.Wtf || caster.MasterMana + FreeProjections >= 1 || HasAlreadyFundedItem(caster));

        bool HasAlreadyFundedItem(Unit caster)
        {
            for (int i = 1; i < progress.Length; i++)
            {
                var id = (ItemId)i;
                if (ItemCatalog.IsProjectionForbidden(id)) continue;
                if (ItemCatalog.IsBlackMarketExclusive(id) && !caster.MasterUpgraded) continue;
                if (progress[i] > 0 && progress[i] >= CostInSeals(id, caster)) return true;
            }
            return false;
        }

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            CanStartProjection(sim, caster, DecodeItem(target.Angle), out _);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            if (caster.Casting != this)
            {
                handled = false;
                return false;
            }
            var nextItem = DecodeItem(target.Angle);
            if (nextItem != ItemId.None && nextItem != ActiveItem && CanStartProjection(sim, caster, nextItem, out _))
            {
                sim.CancelCast(caster, startCooldown: false);
                handled = false;
                return false;
            }
            handled = false;
            return true;
        }

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            var hero = sim.GetMasterTargetHero(caster);
            if (hero == null || !hero.IsAlive) return;

            var item = DecodeItem(caster.CastTarget.Angle);
            int cost = CostInSeals(item, caster);
            int planned = PlannedSeals(sim, caster, item);
            bool alreadyFunded = planned <= 0 && GetProgress(item) >= cost;
            if (planned <= 0 && !alreadyFunded)
            {
                sim.CancelCast(caster, startCooldown: false);
                return;
            }

            ActiveItem = item;
            ActivePlannedSeals = (byte)Math.Min(255, planned);
            ActiveInfusedSeals = 0;
            ActiveCastDuration = alreadyFunded ? 0.25f : planned * SecondsPerMana;
            caster.CastRemaining = ActiveCastDuration;

            var facing = MasterCore.SafeForward(hero);
            MasterCore.Manifest(sim, caster, ActiveCastDuration, hero.Position - facing * 200f);
            Simulation.Face(caster, facing, instant: true);
            caster.MasterCastFacingLocked = true;
        }

        internal override void StepAbility(Simulation sim, Unit master, float masterDt, float heroDt)
        {
            if (master.Casting != this) return;
            var hero = sim.GetMasterTargetHero(master);
            if (hero == null || !hero.IsAlive || ActiveItem == ItemId.None)
            {
                sim.CancelCast(master, startCooldown: true);
                return;
            }

            float elapsed = ActiveCastDuration - master.CastRemaining;
            while (ActiveInfusedSeals < ActivePlannedSeals - 1
                && elapsed >= (ActiveInfusedSeals + 1) * SecondsPerMana - 1e-4f)
            {
                int idx = (int)ActiveItem;
                if (!InfuseOneSeal(sim, master, hero, allowComplete: true))
                {
                    sim.CancelCast(master, startCooldown: false);
                    return;
                }
                if (progress[idx] == 0)
                {
                    master.Casting = null;
                    master.CastRemaining = 0f;
                    ClearActiveCast(master);
                    MasterCore.ReturnWhenFree(master);
                    return;
                }
            }
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var hero = sim.GetMasterTargetHero(caster);
            if (hero != null && hero.IsAlive && ActiveItem != ItemId.None)
            {
                if (ActivePlannedSeals == 0 && GetProgress(ActiveItem) >= CostInSeals(ActiveItem, caster))
                    CompleteFundedItem(sim, caster, hero);
                else if (ActiveInfusedSeals < ActivePlannedSeals)
                    InfuseOneSeal(sim, caster, hero, allowComplete: true);
            }
            ClearActiveCast(caster);
            MasterCore.ReturnWhenFree(caster);
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            ClearActiveCast(caster);
            base.OnCastInterrupted(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ClearActiveCast(caster);

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ClearActiveCast(caster);
            if (sim != null && sim.IsAuthority && IsUnlocked(caster) && MaxFreeProjections > 0)
                FreeProjections = Math.Min(MaxFreeProjections, FreeProjections + 1);
        }

        void ClearActiveCast(Unit caster)
        {
            ActiveItem = ItemId.None;
            ActivePlannedSeals = 0;
            ActiveInfusedSeals = 0;
            ActiveCastDuration = 0f;
            if (caster != null) caster.MasterCastFacingLocked = false;
        }

        void CompleteFundedItem(Simulation sim, Unit master, Unit hero)
        {
            int idx = (int)ActiveItem;
            if (ItemCatalog.IsRelic(ActiveItem) && hero.HasItem(ActiveItem)) return;
            if (!sim.CanReceiveItem(hero, ActiveItem, projected: true)) return;
            progress[idx] = 0;
            if (sim.IsAuthority) sim.GrantProjectedItem(hero, ActiveItem);
            sim.EmitEvent(master.Id, SimEventKind.AbilityCue, master.abilities.IndexOf(this), position: master.Position, secondaryId: idx | CueMaskComplete);
        }

        void SpendOneProjectionSeal(Simulation sim, Unit master)
        {
            if (!sim.Wtf && FreeProjections > 0)
                FreeProjections--;
            else
                MasterCore.SpendMana(master, 1, sim.Wtf);
        }

        bool InfuseOneSeal(Simulation sim, Unit master, Unit hero, bool allowComplete)
        {
            if (!sim.Wtf && FreeProjections <= 0 && master.MasterMana <= 0) return false;
            int idx = (int)ActiveItem;
            if ((uint)idx >= (uint)progress.Length || ActiveItem == ItemId.None) return false;

            int cost = CostInSeals(ActiveItem, master);
            int next = progress[idx] + 1;
            int abilityIndex = master.abilities.IndexOf(this);

            if (next >= cost)
            {
                if (!allowComplete) return false;
                if (ItemCatalog.IsRelic(ActiveItem) && hero.HasItem(ActiveItem)) return false;
                if (!sim.CanReceiveItem(hero, ActiveItem, projected: true)) return false;
                SpendOneProjectionSeal(sim, master);
                ActiveInfusedSeals++;
                progress[idx] = 0;
                if (sim.IsAuthority) sim.GrantProjectedItem(hero, ActiveItem);
                sim.EmitEvent(master.Id, SimEventKind.AbilityCue, abilityIndex, position: master.Position, secondaryId: idx | CueMaskComplete);
                ShiroEvolution.Sync(sim, master);
                return true;
            }

            SpendOneProjectionSeal(sim, master);
            ActiveInfusedSeals++;
            progress[idx] = (byte)Math.Min(255, next);
            ShiroEvolution.Sync(sim, master);
            if (allowComplete && progress[idx] >= CostInSeals(ActiveItem, master)
                && !(ItemCatalog.IsRelic(ActiveItem) && hero.HasItem(ActiveItem))
                && sim.CanReceiveItem(hero, ActiveItem, projected: true))
            {
                progress[idx] = 0;
                if (sim.IsAuthority) sim.GrantProjectedItem(hero, ActiveItem);
                sim.EmitEvent(master.Id, SimEventKind.AbilityCue, abilityIndex, position: master.Position, secondaryId: idx | CueMaskComplete);
                return true;
            }
            sim.EmitEvent(master.Id, SimEventKind.AbilityCue, abilityIndex, position: master.Position, secondaryId: idx);
            return true;
        }

        bool HasAnyProgress()
        {
            for (int i = 1; i < progress.Length; i++)
                if (progress[i] != 0) return true;
            return false;
        }

        internal override bool HasSnapshotState =>
            ActiveItem != ItemId.None || ActivePlannedSeals != 0 || ActiveInfusedSeals != 0
            || ActiveCastDuration != 0f || FreeProjections != 0 || HasAnyProgress();

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)ActiveItem);
            w.Write(ActivePlannedSeals);
            w.Write(ActiveInfusedSeals);
            w.Write(ActiveCastDuration);
            w.Write((byte)Math.Clamp(FreeProjections, 0, 255));
            byte count = 0;
            for (int i = 1; i < progress.Length; i++)
                if (progress[i] != 0) count++;
            w.Write(count);
            for (int i = 1; i < progress.Length; i++)
            {
                if (progress[i] == 0) continue;
                w.Write((byte)i);
                w.Write(progress[i]);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte activeByte = r.ReadByte();
            byte planned = r.ReadByte();
            byte infused = r.ReadByte();
            float dur = r.ReadSingle();
            byte freeProj = r.ReadByte();
            byte count = r.ReadByte();
            if (activeByte > (byte)ItemCatalog.MaxItemId
                || infused > planned
                || !float.IsFinite(dur) || dur < 0f || dur > 600f
                || freeProj > Math.Max(MaxFreeProjections, 32)
                || count > (int)ItemCatalog.MaxItemId)
                throw new InvalidDataException("Bad Shiro projection state.");

            Array.Clear(progress, 0, progress.Length);
            for (int i = 0; i < count; i++)
            {
                byte id = r.ReadByte();
                byte amt = r.ReadByte();
                if (id == 0 || id > (byte)ItemCatalog.MaxItemId || amt == 0)
                    throw new InvalidDataException("Bad Shiro projection progress.");
                progress[id] = amt;
            }
            ActiveItem = (ItemId)activeByte;
            ActivePlannedSeals = planned;
            ActiveInfusedSeals = infused;
            ActiveCastDuration = dur;
            FreeProjections = freeProj;
        }

        internal override void ResetSnapshotState()
        {
            Array.Clear(progress, 0, progress.Length);
            ActiveItem = ItemId.None;
            ActivePlannedSeals = 0;
            ActiveInfusedSeals = 0;
            ActiveCastDuration = 0f;
            FreeProjections = 0;
        }
    }
}
