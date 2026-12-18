using System;
using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class MasterShiroTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static (Simulation sim, Unit hero, Unit master, ShiroSwordBarrage barrage, ShiroProjection proj, int fSlot, int rSlot)
            SpawnShiro(string heroLoadout = Loadouts.Ikki)
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, Loadouts.Shiro);
            var barrage = ShiroSwordBarrage.Of(master);
            var proj = ShiroProjection.Of(master);
            int fSlot = -1, rSlot = -1;
            for (int i = 0; i < master.Abilities.Count; i++)
            {
                if (master.Abilities[i] == barrage) fSlot = i;
                if (master.Abilities[i] is MasterProvisionPassive) rSlot = i;
            }
            return (sim, hero, master, barrage, proj, fSlot, rSlot);
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = (int)MathF.Ceiling(seconds * Simulation.TickRate);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static void AdvanceToEffectiveSeals(Simulation sim, Unit master, int effectiveSeals)
        {
            master.MasterMaxMana = effectiveSeals;
            master.MasterMana = effectiveSeals;
            ShiroEvolution.Sync(sim, master);
        }

        static void SpendSeals(Simulation sim, Unit master, int amount)
        {
            MasterCore.SpendMana(master, amount, wtf: false);
            ShiroEvolution.Sync(sim, master);
        }

        static int HighestStage(Unit master) => ShiroEvolutionModifier.Of(master)?.HighestStage ?? 0;

        [Test]
        public void Stage1_StartDebuffs_MaxSealsTwo_PipeCastAndLinger_ProjectionLocked()
        {
            // Compare Hero with Shirou vs Hero with Kiritsugu (neutral baseline)
            var simBase = new Simulation();
            var baseHero = simBase.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            simBase.SpawnMaster(baseHero, Loadouts.Kiritsugu);

            var (sim, hero, master, barrage, proj, fSlot, rSlot) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 300f, Loadouts.Zenitsu);

            Assert.AreEqual(2, master.MasterMaxMana, "Stage 1 starts at 3 base - 1 penalty = 2 max seals");
            Assert.AreEqual(2, master.MasterMana);
            Assert.AreEqual(25f, barrage.Cooldown, 1e-4f, "Shirou F base cooldown must be 25 s");
            Assert.AreEqual(0.75f, barrage.CastTime, 1e-4f, "Shirou F base cast time must be 0.75 s");
            Assert.AreEqual(1, HighestStage(master));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 1));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 2));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 3));
            Assert.IsFalse(ShiroEvolution.HasAllStages(master));

            // Hero stat debuff -20%, MR -20%, CD +20% (Hero & Master)
            Assert.AreEqual(baseHero.Strength * 0.8f, hero.Strength, 0.05f);
            Assert.AreEqual(baseHero.Agility * 0.8f, hero.Agility, 0.05f);
            Assert.AreEqual(baseHero.Intelligence * 0.8f, hero.Intelligence, 0.05f);
            Assert.AreEqual(baseHero.MagicResistance - 0.20f, hero.MagicResistance, 1e-4f);
            Assert.AreEqual(1.20f, hero.CooldownMultiplier, 1e-4f);
            Assert.AreEqual(1.20f, master.CooldownMultiplier, 1e-4f);

            // R slot is active Projection from Stage 1 / Round 1.
            Assert.IsInstanceOf<ShiroProjection>(sim.ActiveForm(master, rSlot));
            Assert.IsTrue(proj.IsUnlocked(master));
            Assert.IsTrue(proj.CanStartProjection(sim, master, ItemId.GuardCharm, out _));

            // F casts 0.75 s -> launches LVL 1 pipe, lingers 0.6 s after launch
            Assert.AreEqual(1, barrage.EffectiveCombatLevel(master));
            float enemyHpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, enemy.Position).WithMaster(true)));
            Assert.AreSame(barrage, master.Casting);
            Assert.AreEqual(MasterState.Active, master.MasterState);

            StepSeconds(sim, 0.65f);
            Assert.AreSame(barrage, master.Casting, "Still casting at 0.65s");

            StepSeconds(sim, 0.12f); // 0.77 s total: pipe materializing in place (0.05 s) before launch, master lingering
            Assert.IsNull(master.Casting);
            Assert.AreEqual(MasterState.Active, master.MasterState, "Shirou lingers for 0.6s after launching");
            Assert.AreEqual(1, barrage.MaterializingSwords.Count, "Pipe must materialize for 0.05 s before flying");
            Assert.AreEqual(0, sim.Projectiles.Count, "Pipe must not fly while still materializing");

            StepSeconds(sim, 0.06f); // 0.83 s total: pipe finished materializing and launched
            Assert.GreaterOrEqual(sim.Projectiles.Count, 1);
            Assert.AreEqual(1, sim.Projectiles[0].Params.Level, "Stage 1-3 F launches LVL 1 pipe");
            Assert.AreEqual(barrage.Cooldown * 1.20f - barrage.CastTime, barrage.CooldownRemaining, 0.35f, "Master +20% CD applies to F");

            // Pipe hits enemy -> damage + 0.4s stun; after 0.6s linger Shirou parks
            StepSeconds(sim, 0.7f);
            Assert.Less(enemy.Health, enemyHpBefore);
            Assert.AreEqual(MasterState.Parked, master.MasterState, "Shirou returns after 0.6s linger");
        }

        [Test]
        public void MaxSeals_ScaleAcrossRounds_WithPenaltyRemovedOnMasterUpgrade_AndResetOnRematch()
        {
            var sim = new Simulation();
            var hero = sim.Spawn(0, new Vector2(-300f, 0f), 2000f, 300f, Loadouts.Ikki);
            var master = sim.SpawnMaster(hero, Loadouts.Shiro);
            sim.StartMatch(new Vector2(-300f, 0f), new Vector2(300f, 0f), startRoundImmediately: true);

            // R1-5: raw 3 -> effective 2 (use draws so the match does not end before round 16)
            Assert.AreEqual(2, master.MasterMaxMana);
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);
            for (int r = 2; r <= 5; r++)
            {
                sim.EndRound(-1);
                sim.StartRound();
                Assert.AreEqual(2, master.MasterMaxMana, $"Round {r}");
            }

            // R6: raw 4 -> effective 3 (unlocks Stages 2 & 3)
            sim.EndRound(-1);
            sim.StartRound();
            Assert.AreEqual(6, sim.Rounds.RoundNumber);
            Assert.AreEqual(3, master.MasterMaxMana);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 2));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 3));
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);

            // R11: raw 5 -> effective 4 (Stage 5 stays locked until Stage 4's 20 spent seals are met!)
            for (int r = 7; r <= 11; r++) { sim.EndRound(-1); sim.StartRound(); }
            Assert.AreEqual(4, master.MasterMaxMana);
            Assert.IsFalse(ShiroEvolution.HasStage(master, 4));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 5), "Stage 5 must not activate before Stage 4");

            // R16: raw 6 -> effective 5 (Stage 6 stays locked until Stages 4 & 5 are met!)
            for (int r = 12; r <= 16; r++) { sim.EndRound(-1); sim.StartRound(); }
            Assert.AreEqual(5, master.MasterMaxMana);
            Assert.IsFalse(ShiroEvolution.HasStage(master, 6), "Stage 6 must not activate before Stage 4/5");

            // Spending 20 seals at R16 sequentially unlocks Stages 4, 5, and 6 (Stage 7 & -1 penalty still await Master Upgrade)
            master.MasterMana = 20;
            SpendSeals(sim, master, 20);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 4));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 5));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 6));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 7));
            Assert.IsFalse(ShiroEvolution.HasAllStages(master));
            Assert.AreEqual(5, master.MasterMaxMana, "-1 max seal penalty stays until Master Upgrade");
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);

            // Master Upgrade lifts the -1 max seal penalty (-> effective 6) and unlocks Stage 7 (Stages 1..6 already closed)
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 7));
            Assert.IsTrue(ShiroEvolution.HasAllStages(master));
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasAllStages);
            var proj = ShiroProjection.Of(master);
            Assert.AreEqual(60, proj.DiscountPercent(master));
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).MasterUpgraded);
            Assert.IsFalse(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);
            Assert.AreEqual(6, master.MasterMaxMana);

            sim.Rematch();
            Assert.AreEqual(1, sim.Rounds.RoundNumber);
            Assert.AreEqual(2, master.MasterMaxMana);
            Assert.AreEqual(2, master.MasterMana);
            Assert.IsFalse(master.MasterUpgraded);
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);
            Assert.AreEqual(1, HighestStage(master));
            Assert.IsFalse(ShiroEvolution.HasAllStages(master));
        }

        [Test]
        public void Stages2And3_ReduceDebuffs_UnlockSlotRProjection_AndGrantStats()
        {
            var simBase = new Simulation();
            var baseHero = simBase.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            simBase.SpawnMaster(baseHero, Loadouts.Kiritsugu);

            var (sim, hero, master, _, proj, _, rSlot) = SpawnShiro(Loadouts.Ikki);
            AdvanceToEffectiveSeals(sim, master, 3);

            Assert.IsTrue(ShiroEvolution.HasStage(master, 2));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 3));
            // Stage 2: -10% stats/MR, +10% CD; Stage 3: +10% stats -> net 0% stats, -10% MR, +10% CD
            Assert.AreEqual(baseHero.Strength * 1.00f, hero.Strength, 0.05f);
            Assert.AreEqual(baseHero.MagicResistance - 0.10f, hero.MagicResistance, 1e-4f);
            Assert.AreEqual(1.10f, hero.CooldownMultiplier, 1e-4f);
            Assert.AreEqual(1.10f, master.CooldownMultiplier, 1e-4f);

            // Slot R switches to clickable ShiroProjection (Stage 3 = 15% discount)
            Assert.AreSame(proj, sim.ActiveForm(master, rSlot));
            Assert.AreEqual(15, proj.DiscountPercent(master));
            Assert.AreEqual(1, proj.CostInSeals(ItemId.PigBrickPoint, master));
            Assert.AreEqual(5, proj.CostInSeals(ItemId.GuardCharm, master));
            Assert.AreEqual(9, proj.CostInSeals(ItemId.IkkiRelic, master));
            Assert.AreEqual(17, proj.CostInSeals(ItemId.ZelretchSword, master));
            Assert.IsTrue(proj.IsProjectableItem(hero, ItemId.IkkiRelic));
            Assert.IsFalse(proj.IsProjectableItem(hero, ItemId.VespaRelic));

            // Incremental projection of GuardCharm (5 seals = 3 + 2) through slot R
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.GuardCharm).WithMaster(true)));
            Assert.AreSame(proj, master.Casting);
            Assert.AreEqual(3f, proj.ActiveCastDuration, 1e-4f);
            StepSeconds(sim, 3.1f);
            Assert.AreEqual(3, proj.GetProgress(ItemId.GuardCharm));
            Assert.AreEqual(0, master.MasterMana);
            Assert.AreEqual(3, MasterCoreAbility.Of(master).TotalManaSpent);

            master.MasterMana = 3;
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.GuardCharm).WithMaster(true)));
            StepSeconds(sim, 2.1f);
            Assert.AreEqual(0, proj.GetProgress(ItemId.GuardCharm));
            Assert.AreEqual(1, master.MasterMana);
            Assert.AreEqual(5, MasterCoreAbility.Of(master).TotalManaSpent);
            int slot = hero.FindItemSlot(ItemId.GuardCharm);
            Assert.GreaterOrEqual(slot, 0);
            Assert.IsTrue(hero.Inventory[slot].Projected);
            Assert.AreEqual(0, sim.GetSellRefund(hero, slot));
        }

        [Test]
        public void InterruptOrStopMidProjection_KeepsInfusedSeals_AndProjectedZelretchIsOneUseBase()
        {
            var (sim, hero, master, _, proj, _, rSlot) = SpawnShiro(Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);
            AdvanceToEffectiveSeals(sim, master, 3);

            // Interrupt with stun after 1.4s -> 1 seal infused, 2 left
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.GuardCharm).WithMaster(true)));
            StepSeconds(sim, 1.4f);
            sim.ApplyModifier<StunModifier>(master, enemy, 0.5f);
            sim.Step();
            Assert.IsNull(master.Casting);
            Assert.AreEqual(1, proj.GetProgress(ItemId.GuardCharm));
            Assert.AreEqual(2, master.MasterMana);

            // Cancel via Stop after 1.3s -> 2 seals infused, 1 left
            StepSeconds(sim, 0.6f);
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.GuardCharm).WithMaster(true)));
            StepSeconds(sim, 1.3f);
            Assert.IsTrue(sim.Apply(hero, Order.Stop().WithMaster(true)));
            Assert.AreEqual(2, proj.GetProgress(ItemId.GuardCharm));
            Assert.AreEqual(1, master.MasterMana);

            // Projected stackable item (DustOfAppearance, 1000g -> 1 seal) does not merge with bought item
            hero.Gold = 10000;
            Assert.IsTrue(sim.BuyShopItem(hero, ItemId.DustOfAppearance));
            int boughtWard = hero.FindItemSlot(ItemId.DustOfAppearance);
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.DustOfAppearance).WithMaster(true)));
            StepSeconds(sim, 1.1f);
            int projWard = -1;
            for (int s = 0; s < hero.Inventory.Length; s++)
                if (hero.Inventory[s].Id == ItemId.DustOfAppearance && hero.Inventory[s].Projected) projWard = s;
            Assert.GreaterOrEqual(projWard, 0);
            Assert.AreNotEqual(boughtWard, projWard);
            Assert.AreEqual(0, sim.GetSellRefund(hero, projWard));

            // Projected Zelretch (one-use base version even if MasterUpgraded) survives SyncZelretchSword
            master.MasterUpgraded = true;
            master.MasterMana = 20;
            SpendSeals(sim, master, 20 - ShiroEvolution.TotalManaSpent(master));
            AdvanceToEffectiveSeals(sim, master, 5);
            int zCost = proj.CostInSeals(ItemId.ZelretchSword, master); // Stage 7 (60% discount) -> 8 seals
            Assert.AreEqual(8, zCost);
            master.MasterMana = 5;
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.ZelretchSword).WithMaster(true)));
            StepSeconds(sim, 5.1f);
            master.MasterMana = 5;
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.ZelretchSword).WithMaster(true)));
            StepSeconds(sim, 3.1f);
            int zSlot = hero.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(zSlot, 0);
            Assert.IsTrue(hero.Inventory[zSlot].Projected);
            sim.SyncZelretchSword(master);
            Assert.AreEqual(zSlot, hero.FindItemSlot(ItemId.ZelretchSword));

            hero.Abilities[0].CooldownRemaining = 10f;
            Ability combo = null;
            for (int i = 0; i < hero.Abilities.Count; i++)
                if (hero.Abilities[i].IsCombo) { combo = hero.Abilities[i]; break; }
            combo.CooldownRemaining = 40f;
            Assert.IsTrue(sim.UseItem(hero, zSlot));
            Assert.AreEqual(0f, hero.Abilities[0].CooldownRemaining);
            Assert.AreEqual(40f, combo.CooldownRemaining);
            Assert.IsTrue(hero.Inventory[zSlot].IsEmpty);
        }

        [Test]
        public void Stage4_UnlocksAt20SpentSeals_SwitchesFToLvl1Sword_AndAddsMr()
        {
            var simBase = new Simulation();
            var baseHero = simBase.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            simBase.SpawnMaster(baseHero, Loadouts.Kiritsugu);

            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            AdvanceToEffectiveSeals(sim, master, 3);
            Assert.AreEqual(20, ShiroEvolution.Stage4SpentThreshold);
            Assert.IsFalse(ShiroEvolution.HasStage(master, 4));

            // 19 spent seals stays locked; spending the 20th unlocks Stage 4
            master.MasterMana = 30;
            SpendSeals(sim, master, 19);
            Assert.IsFalse(ShiroEvolution.HasStage(master, 4), "Stage 4 must stay locked at 19 spent seals");
            SpendSeals(sim, master, 1);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 4));

            // Net MR = -10% (Stage 2) + 10% (Stage 4) = 0%
            Assert.AreEqual(baseHero.MagicResistance, hero.MagicResistance, 1e-4f);
            Assert.AreEqual(1, barrage.EffectiveCombatLevel(master));

            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(500f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.02f);
            Assert.AreEqual(1, barrage.MaterializingSwords.Count, "Stage 4 sword materializes for 0.05 s before launching");
            Assert.AreEqual(0, sim.Projectiles.Count);
            StepSeconds(sim, 0.06f);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(1, sim.Projectiles[0].Params.Level, "Stage 4 switches F to LVL 1 sword");
            Assert.IsTrue(barrage.IsSwordProjectile(sim.Projectiles[0].Params), "Stage 4 LVL 1 projectile must still be recognized as a sword");
        }

        [Test]
        public void Stage5_TwoSwords_ProjectionDiscount_AndUpgradedSelfOrbitAutoInterceptClash()
        {
            var (sim, hero, master, barrage, proj, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 300f, Loadouts.Ikki);
            AdvanceToEffectiveSeals(sim, master, 4);

            Assert.IsFalse(ShiroEvolution.HasStage(master, 4), "Stage 4 requires 20 spent seals");
            Assert.IsFalse(ShiroEvolution.HasStage(master, 5), "Stage 5 must not unlock before Stage 4");

            // Unlock Stage 4 -> Stage 5 sequentially via 20 spent seals
            master.MasterMana = 20;
            SpendSeals(sim, master, 20);

            Assert.IsTrue(ShiroEvolution.HasStage(master, 4));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 5));
            Assert.AreEqual(2, ShiroEvolution.SwordCount(master));
            Assert.AreEqual(50, proj.DiscountPercent(master), "Stage 5: 5*5% + 25% = 50% discount");
            Assert.AreEqual(75, proj.BlackMarketCostBonusPercent, "Black Market crafting surcharge must be +75%");
            Assert.AreEqual(10500, proj.EffectiveGoldCost(ItemId.FatePig), "6000 * 1.75 = 10500");
            Assert.AreEqual(21875, proj.EffectiveGoldCost(ItemId.Strashilka), "12500 * 1.75 = 21875");
            Assert.AreEqual(3, proj.CostInSeals(ItemId.GuardCharm, master), "5 * 0.50 = 2.5 -> ceil 3");
            Assert.AreEqual(10, proj.CostInSeals(ItemId.ZelretchSword, master), "20 * 0.50 = 10");
            Assert.IsFalse(barrage.AllowsOptionalUnitTarget(master), "Self-orbit must stay locked until Shirou is upgraded");
            Assert.IsFalse(barrage.IsValidTarget(sim, master, CastTarget.On(hero)), "Non-upgraded Stage 5 must reject self-orbit cast");

            // Point-cast F materializes 2 LVL 1 swords (0.05 s) then fires them
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(600f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.02f);
            Assert.AreEqual(2, barrage.MaterializingSwords.Count);
            StepSeconds(sim, 0.06f);
            Assert.AreEqual(2, sim.Projectiles.Count);
            Assert.AreEqual(1, sim.Projectiles[0].Params.Level);
            Assert.AreEqual(1, sim.Projectiles[1].Params.Level);
            StepSeconds(sim, 1.2f); // let projectiles clear
            barrage.CooldownRemaining = 0f;

            // Master Upgrade at Stage 5 unlocks self-orbit (still 2 swords; Stage 6/7 remain locked until 5 max seals)
            master.MasterUpgraded = true;
            ShiroEvolution.Sync(sim, master);
            Assert.IsFalse(ShiroEvolution.HasStage(master, 6));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 7));
            Assert.IsTrue(barrage.AllowsOptionalUnitTarget(master));

            // Self-cast F (unit-targeted on own hero) grants 12s orbiting sword shield (2/2 swords, +1 every 5s)
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            var orbit = ShiroSwordOrbitModifier.Of(hero);
            Assert.IsNotNull(orbit);
            Assert.AreEqual(12f, orbit.TotalDuration, 1e-4f);
            Assert.AreEqual(5f, orbit.RegenInterval, 1e-4f);
            Assert.AreEqual(2, orbit.Swords);
            Assert.AreEqual(2, orbit.MaxSwords);
            Assert.IsTrue(orbit.TryGetOverheadBadge(out string prefix, out int cnt, out int max));
            Assert.AreEqual("МЕЧИ", prefix);
            Assert.AreEqual(2, cnt);
            Assert.AreEqual(2, max);

            // Enemy dashes diagonally across the wider 880u detect radius -> orbit auto-launches LVL 1 sword & clashes LVL 1 dash!
            Assert.AreEqual(1, orbit.SwordLevel, "Orbit swords must be LVL 1");
            enemy.Position = new Vector2(720f, 180f);
            var dashP = DashParams.Default(60f);
            dashP.Level = 1;
            sim.StartDash(enemy, enemy.Abilities[0], new Vector2(-100f, -220f), 1100f, dashP);
            StepSeconds(sim, 0.55f);
            Assert.Less(orbit.Swords, 2, "Orbit shield should spend a sword to intercept enemy dash within expanded radius");
            Assert.IsNull(enemy.Dash, "LVL 1 orbiting sword must steer into and cancel enemy LVL 1 dash");

            // Sword must NOT regenerate after 3.1 s, and MUST regenerate back to 2/2 after 5 s total
            StepSeconds(sim, 3.1f);
            Assert.Less(orbit.Swords, 2, "Orbit sword must not regenerate at 3.1 s now that interval is 5 s");
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(2, orbit.Swords, "Orbit regenerates +1 sword every 5 seconds");

            // Orbit expires after 12 s total duration
            StepSeconds(sim, 7.0f);
            Assert.IsNull(ShiroSwordOrbitModifier.Of(hero), "Orbit shield must expire after 12 s");
        }

        [Test]
        public void Stage6_RemovesThreeDebuffs_KeepsManaPenalty_ThreeSwords_AndCdr()
        {
            var simBase = new Simulation();
            var baseHero = simBase.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            simBase.SpawnMaster(baseHero, Loadouts.Kiritsugu);

            var (sim, hero, master, _, _, _, _) = SpawnShiro(Loadouts.Ikki);
            AdvanceToEffectiveSeals(sim, master, 5);
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);

            Assert.IsTrue(ShiroEvolution.HasStage(master, 6));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 7));
            Assert.IsFalse(ShiroEvolution.HasAllStages(master));
            Assert.AreEqual(3, ShiroEvolution.SwordCount(master));
            // All 3 debuffs gone -> net +10% stats, +10% MR, -10% CDR
            Assert.AreEqual(baseHero.Strength * 1.10f, hero.Strength, 0.05f);
            Assert.AreEqual(baseHero.MagicResistance + 0.10f, hero.MagicResistance, 1e-4f);
            Assert.AreEqual(0.90f, hero.CooldownMultiplier, 1e-4f);
            Assert.AreEqual(0.90f, master.CooldownMultiplier, 1e-4f);
            // -1 max seal penalty still applies until Master Upgrade
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty);
            Assert.AreEqual(5, MasterCore.MaxManaForRound(Loadouts.Shiro, 16, masterUpgraded: false));
        }

        [Test]
        public void Stage7_FourSwords_ClashLossSlowsEnemyAttack_AndEnemyTargetHomingSwords()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            AdvanceToEffectiveSeals(sim, master, 5);
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);

            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.IsTrue(ShiroEvolution.HasStage(master, 7));
            Assert.IsTrue(ShiroEvolution.HasAllStages(master));
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasAllStages);
            var proj = ShiroProjection.Of(master);
            Assert.AreEqual(60, proj.DiscountPercent(master));
            Assert.AreEqual(4, ShiroEvolution.SwordCount(master));

            // 1) Clash-loss slow: materialize (0.05 s) then launch 4 LVL 1 swords into an enemy LVL 3 dash -> swords lose clash & slow dash by -30%/sword
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(220f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.08f);
            Assert.AreEqual(4, sim.Projectiles.Count);

            var dashP = DashParams.Default(90f);
            dashP.Duration = 2f;
            dashP.Level = 3;
            sim.StartDash(enemy, enemy.Abilities[0], new Vector2(-450f, 0f), 900f, dashP);
            StepSeconds(sim, 0.35f);
            Assert.GreaterOrEqual(barrage.LatchedSwords.Count, 1, "Stage 7 swords that lose LVL clash must latch");
            Assert.GreaterOrEqual(barrage.LatchedSwords[0].AttackId, 0,
                "LVL 1 sword must lose clash and latch onto LVL 3 dash rather than stunning it before clash");
            Assert.Less(MathF.Cos(barrage.LatchedSwords[0].OffsetAngle), -0.4f,
                "Sword flying from -X into enemy dasher at +X must latch on the -X entry side");
            Assert.Greater(MathF.Cos(barrage.LatchedSwords[0].PushAngle), 0.4f,
                "Latched sword must keep its +X flight thrust direction against the enemy dash");
            Assert.IsFalse(barrage.LatchedSwords[0].FromHoming, "Linear F sword must keep non-homing style on latch");
            if (enemy.Dash != null)
            {
                float expectedScale = MathF.Max(0.05f, 1f - 0.30f * barrage.LatchedSwords.Count);
                Assert.LessOrEqual(enemy.Dash.Clock.Scale, expectedScale + 0.02f, "Each latched sword slows enemy dash by 30%");
            }

            // Clear slowed LVL 3 dash & cooldown for enemy-target test
            if (enemy.Dash != null) sim.EndDash(enemy, DashEnd.Interrupted);
            StepSeconds(sim, 0.8f);
            barrage.CooldownRemaining = 0f;
            enemy.Position = new Vector2(450f, 0f);
            float hpBefore = enemy.Health;

            // 2) Enemy-target F spawns 4 orbiting homing swords with 0.2 s stagger between launches
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, enemy.Id, enemy.Position).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.05f); // cast finishes -> 4 suspended swords waiting 0.5 s
            Assert.AreEqual(enemy.Id, barrage.PendingHomingTargetId);
            Assert.AreEqual(4, barrage.PendingHomingTotal);
            Assert.AreEqual(0, barrage.PendingHomingFired);
            float angleStart = barrage.PendingHomingBaseAngle;

            StepSeconds(sim, 0.25f); // swords orbit around target while waiting
            Assert.AreNotEqual(angleStart, barrage.PendingHomingBaseAngle, "Pending homing swords must orbit around target before launch");
            Assert.AreEqual(0, barrage.PendingHomingFired);

            StepSeconds(sim, 0.22f); // 1st sword just launched (at 0.50 s), still mid-flight; 2nd waits for 0.70 s
            Assert.AreEqual(1, barrage.PendingHomingFired, "Only 1st sword should have launched before 0.2 s stagger elapses");
            Assert.IsTrue(sim.Projectiles.Count >= 1 && sim.Projectiles[0].Params.Level == 1, "Enemy-target homing swords must be LVL 1");
            Assert.IsTrue(barrage.IsSwordProjectile(sim.Projectiles[0].Params), "Enemy-target homing LVL 1 sword must still be recognized as a sword");
            StepSeconds(sim, 0.98f); // remaining 3 swords launch at 0.70 / 0.90 / 1.10 s and hit
            Assert.Less(enemy.Health, hpBefore, "Enemy-target homing swords must deal damage");
            Assert.IsTrue(enemy.IsStunned || enemy.LastDamagedTick > 0, "Enemy-target homing swords must hit & micro-stun");
        }

        [Test]
        public void Stage7_OrbitSwordsStagger_SlowLvl3Projectile_AndSuppressClashCallout()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(820f, 0f), 3000f, 300f, Loadouts.Vespa);
            // Unlock Stages 1..7 sequentially (5 max seals + 25 spent seals + Master Upgrade).
            AdvanceToEffectiveSeals(sim, master, 5);
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.IsTrue(ShiroEvolution.HasAllStages(master));
            Assert.IsTrue(ShiroEvolution.UsesSwords(master));

            // Self-cast F (unit-targeted on own hero) grants 4 LVL 1 swords.
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            var orbit = ShiroSwordOrbitModifier.Of(hero);
            Assert.IsNotNull(orbit);
            Assert.AreEqual(4, orbit.Swords);
            Assert.AreEqual(1, orbit.SwordLevel, "Stage 5-7 orbit swords must be LVL 1");

            // Enemy fires a LVL 3 projectile toward hero -> Stage 7 launches swords one by one with 0.1 s stagger!
            var pParams = ProjectileParams.Linear(60f, level: 3, destroyOnHit: true);
            var enemyProj = sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 1100f, 1600f, 3.0f, pParams, origin: enemy.Position);
            Assert.IsNotNull(enemyProj);

            sim.Step(); // Tick 1: only 1st sword starts materializing (0.15 s before flying, 0.1 s stagger before 2nd).
            Assert.AreEqual(3, orbit.Swords, "Only 1 sword should materialize on the first tick");
            Assert.AreEqual(1, barrage.MaterializingSwords.Count, "1st orbit sword must materialize in place before launching");
            Assert.AreEqual(1, sim.Projectiles.Count, "Only enemy projectile is flying while 1st sword materializes");
            StepSeconds(sim, 0.05f);
            Assert.AreEqual(3, orbit.Swords, "2nd sword must wait for the 0.1 s spawn delay");

            bool sawClashOrPierce = false;
            int ticks = (int)MathF.Ceiling(0.65f * Simulation.TickRate);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.UnitId == master.Id && (ev.Kind == SimEventKind.AttackClash || ev.Kind == SimEventKind.DefensePierced))
                        sawClashOrPierce = true;
                }
            }

            Assert.AreEqual(0, orbit.Swords, "All 4 Stage 7 swords should launch over ~0.3 s stagger");
            Assert.GreaterOrEqual(barrage.LatchedSwords.Count, 3, "Stage 7 swords must latch onto LVL 3 projectile");
            Assert.IsFalse(sawClashOrPierce, "Slowing swords must NOT emit AttackClash or DefensePierced callouts");
            Assert.LessOrEqual(enemyProj.Clock.Scale, 0.15f, "Latched Stage 7 swords must heavily slow LVL 3 enemy projectile (-30%/sword)");
            Assert.Less(MathF.Cos(barrage.LatchedSwords[0].OffsetAngle), -0.2f);
            Assert.Greater(MathF.Cos(barrage.LatchedSwords[0].PushAngle), 0.2f);
        }

        [Test]
        public void OrbitPacing_SingleSwordVsLowerLvl_AndWaitForBreakWithoutStage7()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(820f, 0f), 3000f, 300f, Loadouts.Vespa);
            AdvanceToEffectiveSeals(sim, master, 4); // Stage 5 (2 swords, upgraded -> orbit unlocked, NOT Stage 7)
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);
            master.MasterUpgraded = true;
            ShiroEvolution.Sync(sim, master);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 5));
            Assert.IsFalse(ShiroEvolution.HasStage(master, 7));

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            var orbit = ShiroSwordOrbitModifier.Of(hero);
            Assert.AreEqual(2, orbit.Swords);

            // 1) Enemy fires LVL 1 projectile -> ONLY 1 sword launches (never both!)
            var lowP = ProjectileParams.Linear(50f, level: 1, destroyOnHit: true);
            sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 900f, 1400f, 3.0f, lowP, origin: enemy.Position);
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(1, orbit.Swords, "Only 1 sword must launch against a LVL 1 projectile");

            // Refill to 2 swords and test higher-LVL (LVL 3) without Stage 7: 2nd sword must NOT launch until 1st breaks!
            orbit.InitSlots(2);
            enemy.Position = new Vector2(820f, 0f);
            var highP = ProjectileParams.Linear(50f, level: 3, destroyOnHit: true);
            sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(-1f, 0f), 600f, 1400f, 4.0f, highP, origin: enemy.Position);
            sim.Step();
            Assert.AreEqual(1, orbit.Swords, "1st sword begins materializing against LVL 3");
            Assert.AreEqual(1, barrage.MaterializingSwords.Count);
            StepSeconds(sim, 0.12f); // 0.05s materialize + 0.07s flight: 1st sword is flying, 2nd must still wait!
            Assert.AreEqual(1, orbit.Swords, "Without Stage 7, 2nd sword must wait until the 1st sword breaks");
            StepSeconds(sim, 0.30f); // 1st sword collides & breaks -> 2nd sword spawns to try again!
            Assert.AreEqual(0, orbit.Swords, "After 1st sword breaks against LVL 3, 2nd sword spawns");
        }

        [Test]
        public void Stage7_LatchedSwords_KeepOwnEntrySide_AndPushEnemyProjectileAndDash()
        {
            var (sim, hero, master, barrage, _, _, _) = SpawnShiro(Loadouts.Ikki);
            hero.Position = new Vector2(-600f, 0f);
            var enemy = sim.Spawn(1, new Vector2(0f, 0f), 3000f, 300f, Loadouts.Vespa);
            AdvanceToEffectiveSeals(sim, master, 5);
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));

            // 1) Enemy LVL 3 projectile flies along +X from (0, 0).
            var enemyProj = sim.LaunchProjectile(enemy, enemy.Abilities[0], new Vector2(1f, 0f), 800f, 2000f, 3.0f,
                ProjectileParams.Linear(50f, level: 3, destroyOnHit: true), origin: new Vector2(0f, 0f));

            // Fire one Stage 7 sword from BELOW (+Y) and one from ABOVE (-Y) into the projectile -> each must stick on ITS OWN side!
            // Projectile moves 800 u/s along +X; sword moves 1800 u/s along +Y from y=-150 -> meets at t=0.083 s, x=67!
            var pSword = ProjectileParams.Linear(48f, level: 1, destroyOnHit: true);
            sim.LaunchProjectile(master, barrage, new Vector2(0f, 1f), 1800f, 1200f, 1.5f, pSword, origin: new Vector2(67f, -150f));
            StepSeconds(sim, 0.16f);
            Assert.AreEqual(1, barrage.LatchedSwords.Count, "Bottom sword must latch onto LVL 3 projectile");
            Assert.Less(barrage.LatchedSwords[0].OffsetY, -30f, "Bottom sword must stick on the -Y bottom side");
            Assert.Greater(MathF.Sin(barrage.LatchedSwords[0].PushAngle), 0.7f, "Bottom sword must push toward +Y");

            float yAfterLatch = enemyProj.Position.Y;
            StepSeconds(sim, 0.30f);
            Assert.Greater(enemyProj.Position.Y, yAfterLatch + 45f, "Side-latched sword must physically push projectile toward +Y");

            // Now latch a second sword from ABOVE (-Y push) -> must stick on +Y side, NOT teleport to the bottom sword!
            var pPos = enemyProj.Position;
            sim.LaunchProjectile(master, barrage, new Vector2(0f, -1f), 1800f, 1200f, 1.5f, pSword, origin: new Vector2(pPos.X + 50f, pPos.Y + 140f));
            StepSeconds(sim, 0.14f);
            Assert.AreEqual(2, barrage.LatchedSwords.Count);
            Assert.Greater(barrage.LatchedSwords[1].OffsetY, 30f, "Top sword must stay on +Y side without teleporting to bottom sword");

            // 2) Enemy LVL 3 dash moving along +X hit from BELOW (+Y push) -> dasher gets physically shoved toward +Y!
            sim.DestroyProjectile(enemyProj);
            StepSeconds(sim, 0.05f);
            enemy.Position = new Vector2(0f, 0f);
            var dashP = DashParams.Default(80f);
            dashP.Duration = 1.5f;
            dashP.Level = 3;
            sim.StartDash(enemy, enemy.Abilities[0], new Vector2(1200f, 0f), 800f, dashP);
            sim.LaunchProjectile(master, barrage, new Vector2(0f, 1f), 1800f, 1200f, 1.5f, pSword, origin: new Vector2(62f, -140f));
            StepSeconds(sim, 0.45f);
            Assert.GreaterOrEqual(barrage.LatchedSwords.Count, 1);
            Assert.Greater(enemy.Position.Y, 35f, "Side-latched sword must physically push dashing enemy off-course toward +Y");
            // 3) Parallel linear F swords hitting an enemy carry them along flight vector AND keep their own lateral lanes (no stacking)!
            if (enemy.Dash != null) sim.EndDash(enemy, DashEnd.Interrupted);
            StepSeconds(sim, 0.05f);
            enemy.Position = new Vector2(200f, 0f);
            float xBeforeCarry = enemy.Position.X;
            var pBlade = ProjectileParams.Linear(barrage.SwordRadius, level: 1, destroyOnHit: true);
            pBlade.ForwardRadius = barrage.SwordForwardRadius;
            pBlade.CollisionRadius = barrage.SwordCollisionRadius;
            sim.LaunchProjectile(master, barrage, new Vector2(1f, 0f), 1500f, 1200f, 1.0f, pBlade, origin: new Vector2(80f, -22f));
            sim.LaunchProjectile(master, barrage, new Vector2(1f, 0f), 1500f, 1200f, 1.0f, pBlade, origin: new Vector2(80f, 22f));
            StepSeconds(sim, 0.12f);
            Assert.IsNotNull(enemy.Knockback, "Regular F sword hit must apply carry knockback along flight direction");
            Assert.AreEqual(2, barrage.LatchedSwords.Count, "Both parallel carry swords must stay visually pinned");
            Assert.Greater(MathF.Abs(barrage.LatchedSwords[0].OffsetY - barrage.LatchedSwords[1].OffsetY), 36f,
                "Parallel swords must keep their own lateral impact offsets instead of stacking into one point");
            Assert.LessOrEqual(MathF.Abs(barrage.LatchedSwords[0].OffsetY), 28f, "Carry sword must stay embedded within hero torso width");
            Assert.LessOrEqual(MathF.Abs(barrage.LatchedSwords[1].OffsetY), 28f, "Carry sword must stay embedded within hero torso width");
            StepSeconds(sim, 0.30f);
            Assert.Greater(enemy.Position.X, xBeforeCarry + 200f, "Regular F sword must physically carry enemy ~300u forward");
            Assert.AreEqual(0, barrage.LatchedSwords.Count, "Carry swords clear once knockback ends");
        }

        [Test]
        public void SwordVolley_SlenderBladeHitbox_DoesNotPhantomHitSideOrBehindTargets()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);
            var enemy = sim.Spawn(1, new Vector2(450f, 44f), 3000f, 300f, Loadouts.Zenitsu);
            float oneHit = sim.EstimateHitDamage(hero, enemy, hero.Intelligence * barrage.SwordIntMultiplier, magical: true);

            // 1) Enemy between Sword 2 (+22) and Sword 3 (+66): only Swords 2 & 3 hit; Sword 1 (-22, 66u away) & Sword 0 (-66) fly past!
            float hpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(600f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.08f);
            Assert.AreEqual(4, sim.Projectiles.Count);
            StepSeconds(sim, 0.42f);
            Assert.AreEqual(2, barrage.LatchedSwords.Count, "Only the 2 overlapping swords must hit and latch");
            Assert.AreEqual(2, sim.Projectiles.Count, "The 3rd and 4th off-axis swords must fly cleanly past");
            Assert.AreEqual(oneHit * 2f, hpBefore - enemy.Health, 0.5f, "Exactly 2 sword hits of damage must register");
            StepSeconds(sim, 0.8f);

            // 2) Enemy dead-on a single sword lane (+22): only that 1 sword hits; neighboring lanes (44u away) miss!
            barrage.CooldownRemaining = 0f;
            enemy.Position = new Vector2(450f, 22f);
            enemy.Health = enemy.MaxHealth;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(600f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.50f);
            Assert.AreEqual(1, barrage.LatchedSwords.Count, "Only the sword aligned with the target must hit");
            Assert.AreEqual(3, sim.Projectiles.Count, "Neighboring swords 44u away must fly past");
            Assert.AreEqual(oneHit, enemy.MaxHealth - enemy.Health, 0.5f);
            StepSeconds(sim, 0.8f);

            // 3) Enemy dead-center (y = 0): only the 2 inner swords (±22) hit; outer swords (±66) miss!
            barrage.CooldownRemaining = 0f;
            enemy.Position = new Vector2(450f, 0f);
            enemy.Health = enemy.MaxHealth;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(600f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.50f);
            Assert.AreEqual(2, barrage.LatchedSwords.Count, "Only the 2 inner swords (±22u) must hit center target");
            Assert.AreEqual(2, sim.Projectiles.Count, "Outer swords (±66u) must fly past");
            StepSeconds(sim, 0.8f);

            // 4) Enemy standing behind Shirou must NOT be hit by forward F swords!
            barrage.CooldownRemaining = 0f;
            enemy.Position = new Vector2(-260f, 0f); // Shirou manifests at (-200, 0) aiming +X
            enemy.Health = enemy.MaxHealth;
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, new Vector2(600f, 0f)).WithMaster(true)));
            StepSeconds(sim, 1.35f);
            Assert.AreEqual(enemy.MaxHealth, enemy.Health, 1e-3f, "Forward sword must not hit an enemy standing behind Shirou");
            StepSeconds(sim, 0.8f);

            // 5) Orbit interceptor uses narrow unit-hit radius (misses bystander 55u sideways) while still intercepting target projectile!
            barrage.CooldownRemaining = 0f;
            enemy.Position = new Vector2(360f, 55f);
            enemy.Health = enemy.MaxHealth;
            var shooter = sim.Spawn(1, new Vector2(780f, 0f), 3000f, 300f, Loadouts.Vespa);
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            var incoming = sim.LaunchProjectile(shooter, shooter.Abilities[0], new Vector2(-1f, 0f), 700f, 1400f, 3f,
                ProjectileParams.Linear(48f, level: 1, destroyOnHit: true), origin: shooter.Position);
            StepSeconds(sim, 0.45f);
            bool incomingAlive = false;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i] == incoming) { incomingAlive = true; break; }
            Assert.IsFalse(incomingAlive, "Orbit interceptor must still intercept incoming LVL 1 projectile");
            Assert.AreEqual(enemy.MaxHealth, enemy.Health, 1e-3f, "Orbit interceptor must not phantom-hit bystander 55u off its path");
        }

        [Test]
        public void SoloMode_UnlocksAllSevenStagesAutomatically()
        {
            var sim = new Simulation();
            sim.Rounds.UniversalShop = true; // Solo training flag
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var master = sim.SpawnMaster(hero, Loadouts.Shiro);

            Assert.AreEqual(6, master.MasterMaxMana);
            Assert.AreEqual(6, master.MasterMana);
            Assert.IsTrue(master.MasterUpgraded);
            for (int s = 1; s <= 7; s++)
                Assert.IsTrue(ShiroEvolution.HasStage(master, s), $"Stage {s} must be unlocked in solo mode");
            Assert.IsTrue(ShiroEvolution.HasAllStages(master));
            Assert.IsTrue(ShiroEvolutionModifier.Of(hero).HasAllStages);
            var proj = ShiroProjection.Of(master);
            Assert.AreEqual(proj.MaxFreeProjections, proj.FreeProjections, "Solo mode should top up free projections");
            Assert.AreEqual(60, proj.DiscountPercent(master));
        }

        [Test]
        public void SnapshotRoundTrip_PreservesEvolutionOrbitBarrageProjectionAndProjectedFlag()
        {
            var (sim, hero, master, barrage, proj, fSlot, rSlot) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);
            AdvanceToEffectiveSeals(sim, master, 5);
            master.MasterMana = 25;
            SpendSeals(sim, master, 25);
            sim.AddHolyGrailShards(hero, 1);
            sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade);

            // Project a ward (2500g -> 2 seals at Stage 7) -> Projected = true
            master.MasterMana = 5;
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.WardObserver).WithMaster(true)));
            StepSeconds(sim, 2.1f);

            // Self-orbit shield
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            barrage.CooldownRemaining = 0f;

            // Partial projection progress saved before enemy-target homing
            master.MasterMana = 3;
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.GuardCharm).WithMaster(true)));
            StepSeconds(sim, 1.2f);
            Assert.IsTrue(sim.Apply(hero, Order.Stop().WithMaster(true)));

            // Enemy-target homing pending state (0.5 s delay) + active GuardCharm cast simultaneously
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, enemy.Id, enemy.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            Assert.IsTrue(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.GuardCharm).WithMaster(true)));
            StepSeconds(sim, 0.1f);

            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) sim.WriteState(w);
                bytes = ms.ToArray();
            }

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);

            var mHero = mirror.GetUnit(hero.Id);
            var mMaster = mirror.GetUnit(master.Id);
            var mBarrage = ShiroSwordBarrage.Of(mMaster);
            var mProj = ShiroProjection.Of(mMaster);
            var mOrbit = ShiroSwordOrbitModifier.Of(mHero);

            Assert.AreEqual(Loadouts.Shiro, mMaster.Loadout);
            Assert.AreEqual(HighestStage(master), HighestStage(mMaster));
            Assert.AreEqual(ShiroEvolutionModifier.Of(hero).MasterUpgraded, ShiroEvolutionModifier.Of(mHero).MasterUpgraded);
            Assert.AreEqual(ShiroEvolutionModifier.Of(hero).HasMaxSealPenalty, ShiroEvolutionModifier.Of(mHero).HasMaxSealPenalty);
            Assert.AreEqual(MasterCoreAbility.Of(master).TotalManaSpent, MasterCoreAbility.Of(mMaster).TotalManaSpent);
            Assert.IsNotNull(mOrbit);
            Assert.AreEqual(4, mOrbit.MaxSwords);
            Assert.AreEqual(ShiroSwordOrbitModifier.Of(hero).ActiveSlotMask, mOrbit.ActiveSlotMask);
            Assert.AreEqual(ShiroSwordOrbitModifier.Of(hero).OrbitAngle, mOrbit.OrbitAngle, 1e-4f);
            Assert.AreEqual(enemy.Id, mBarrage.PendingHomingTargetId);
            Assert.AreEqual(4, mBarrage.PendingHomingTotal);
            Assert.AreEqual(ItemId.GuardCharm, mProj.ActiveItem);
            Assert.AreEqual(1, mProj.GetProgress(ItemId.GuardCharm));
            Assert.AreEqual(proj.FreeProjections, mProj.FreeProjections);
            int wardSlot = mHero.FindItemSlot(ItemId.WardObserver);
            Assert.GreaterOrEqual(wardSlot, 0);
            Assert.IsTrue(mHero.Inventory[wardSlot].Projected);
        }

        [Test]
        public void Targeting_StrictUnitTargetOnly_GroundClicksNearHeroOrEnemyFirePointBarrage()
        {
            var (sim, hero, master, barrage, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 3000f, 300f, Loadouts.Zenitsu);
            AdvanceToEffectiveSeals(sim, master, 4);
            master.MasterMana = 25;
            SpendSeals(sim, master, 25); // Stage 5 (not upgraded -> unit targeting still disabled)

            Assert.IsFalse(barrage.AllowsOptionalUnitTarget(master), "Non-upgraded Stage 5 must not enable self-orbit targeting");
            Assert.IsFalse(barrage.IsValidTarget(sim, master, CastTarget.On(hero)), "Non-upgraded Stage 5 must reject own hero target");

            // Upgrade at Stage 5: SelfOrbit unlocked, Stage 7 (EnemyHoming) still locked until 5 max seals!
            sim.AddHolyGrailShards(hero, 1);
            Assert.IsTrue(sim.SpendHolyGrailShard(hero, RoundState.BoonMasterUpgrade));
            Assert.IsTrue(barrage.AllowsOptionalUnitTarget(master), "Upgraded Stage 5+ must enable optional unit targeting for self/ally orbit");
            Assert.IsTrue(barrage.IsValidTarget(sim, master, CastTarget.On(hero)), "Upgraded Stage 5+ allows targeting own hero");
            Assert.IsFalse(barrage.IsValidTarget(sim, master, CastTarget.On(enemy)), "Stage 5-6 must reject enemy unit target");

            // Ground click right beside own hero (no unit target) must fire directional Point barrage, NOT SelfOrbit!
            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, hero.Position + new Vector2(20f, 0f)).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.08f);
            Assert.IsNull(ShiroSwordOrbitModifier.Of(hero), "Ground click near own hero must NOT trigger SelfOrbit");
            Assert.AreEqual(2, sim.Projectiles.Count, "Ground click near own hero must fire linear Point swords");

            StepSeconds(sim, 1.2f);
            barrage.CooldownRemaining = 0f;

            // Advance to 5 max seals -> Stage 6 & Stage 7 unlock! Ground click at enemy position must STILL fire Point barrage, NOT EnemyHoming!
            AdvanceToEffectiveSeals(sim, master, 5);
            Assert.IsTrue(ShiroEvolution.HasStage(master, 7));
            Assert.IsTrue(barrage.IsValidTarget(sim, master, CastTarget.On(enemy)));

            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, enemy.Position).WithMaster(true)));
            StepSeconds(sim, barrage.CastTime + 0.08f);
            Assert.AreEqual(-1, barrage.PendingHomingTargetId, "Ground click on enemy position must NOT trigger EnemyHoming");
            Assert.AreEqual(4, sim.Projectiles.Count, "Ground click at enemy position must fire 4 linear Point swords");

            StepSeconds(sim, 1.2f);
            barrage.CooldownRemaining = 0f;

            // Enemy outside EnemyCastRange (> 900u) is rejected as a unit target so PlayerInput falls through to Point cast.
            enemy.Position = new Vector2(1100f, 0f);
            Assert.IsFalse(barrage.IsValidTarget(sim, master, CastTarget.On(enemy)), "Enemy beyond EnemyCastRange must not be a valid unit target");

            // Enemy within EnemyCastRange targeted directly emits CueHomingSwordHit on impact.
            enemy.Position = new Vector2(450f, 0f);
            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, enemy.Id, enemy.Position).WithMaster(true)));
            bool sawHomingHitCue = false;
            int ticks = (int)MathF.Ceiling(2.4f * Simulation.TickRate);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.UnitId == master.Id && ev.Kind == SimEventKind.AbilityCue && ev.SecondaryId == ShiroSwordBarrage.CueHomingSwordHit)
                        sawHomingHitCue = true;
                }
            }
            Assert.IsTrue(sawHomingHitCue, "Enemy-target homing sword impact must emit CueHomingSwordHit");
        }

        [Test]
        public void SwordBarrage_MasterDamageSource_DoesNotTriggerLeiHengLifestealOrInnerStrength()
        {
            var (sim, hero, master, _, _, fSlot, _) = SpawnShiro(Loadouts.LeiHeng);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 4000f, 300f, Loadouts.Proto);

            // Activate LeiHengD Shin skill lifesteal (Red 1 + required rounds spent).
            sim.AddTalentCurrency(hero, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(hero, LeiHengTalents.LeiHengRed));
            LeiHengD.Of(hero).RoundsSpentThisRound = LeiHengTalents.ShinRequiredRoundsSpent;
            sim.Step();
            Assert.IsNotNull(LeiHengShinModifier.Of(hero), "Shin modifier must be active for skill lifesteal check");
            Assert.Greater(LeiHengShinModifier.Of(hero).SkillLifestealPercent, 0f);

            var f = LeiHengF.Of(hero);
            hero.Health = hero.MaxHealth * 0.5f;
            f.OutOfCombatTime = 0f;
            float heroHpBefore = hero.Health;
            float enemyHpBefore = enemy.Health;

            Assert.IsTrue(sim.Apply(hero, Order.Cast(fSlot, enemy.Position).WithMaster(true)));
            StepSeconds(sim, 1.60f);

            Assert.Less(enemy.Health, enemyHpBefore, "Shirou sword barrage must deal damage to enemy");
            Assert.AreEqual(0, f.EarnedStacks, "Master Shirou sword barrage must NOT grant LeiHengF Inner Strength stacks");
            Assert.AreEqual(heroHpBefore, hero.Health, 1e-3f, "Master Shirou sword barrage must NOT trigger LeiHengD Shin skill lifesteal");

            // Control: hero ability damage still grants Inner Strength stack and triggers Shin skill lifesteal.
            sim.ApplyDamage(hero, enemy, 200f);
            Assert.AreEqual(1, f.EarnedStacks);
            Assert.Greater(hero.Health, heroHpBefore);
        }

        [Test]
        public void OrbitShield_InterceptsZeroLevelClashingVespaQDash()
        {
            var (sim, hero, master, _, _, fSlot, _) = SpawnShiro(Loadouts.Ikki);
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);

            Assert.IsTrue(sim.Apply(hero, Order.CastOn(fSlot, hero.Id, hero.Position).WithMaster(true)));
            StepSeconds(sim, 1.05f);
            var orbit = ShiroSwordOrbitModifier.Of(hero);
            Assert.IsNotNull(orbit);
            Assert.AreEqual(4, orbit.Swords);

            var vespa = sim.Spawn(1, new Vector2(700f, 0f), 2000f, 300f, Loadouts.Vespa);
            int qSlot = -1;
            for (int i = 0; i < vespa.Abilities.Count; i++)
                if (vespa.Abilities[i] is VespaQ) { qSlot = i; break; }
            Assert.GreaterOrEqual(qSlot, 0);
            Assert.AreEqual(0, vespa.Abilities[qSlot].EffectiveCombatLevel(vespa), "Vespa Q must be LVL 0");

            Assert.IsTrue(sim.Apply(vespa, Order.Cast(qSlot, hero.Position)));
            bool sawVespaDashCollide = false;
            int ticks = TestTime.Ticks(0.45f);
            for (int t = 0; t < ticks; t++)
            {
                sim.Step();
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.UnitId == vespa.Id && ev.Kind == SimEventKind.DashEnd && ev.DashEnd == DashEnd.Collide)
                        sawVespaDashCollide = true;
                }
            }
            Assert.IsTrue(sawVespaDashCollide, "Shirou orbit sword must intercept and clash-cancel LVL 0 ClashesAtZeroLevel Vespa Q dash");
            Assert.AreEqual(3, orbit.Swords, "Orbit shield should spend exactly 1 sword against LVL 0 Vespa Q");
            Assert.AreEqual(hero.MaxHealth, hero.Health, 1e-3f, "Intercepted Vespa Q must not reach hero");

            // Non-clashing LVL 0 dash must NOT trigger an orbit sword launch.
            StepSeconds(sim, 0.20f);
            vespa.Position = new Vector2(700f, 0f);
            var noClash = DashParams.Default(60f);
            noClash.Level = 0;
            noClash.ClashesAtZeroLevel = false;
            sim.StartDash(vespa, vespa.Abilities[qSlot], new Vector2(300f, 0f), 1200f, noClash);
            StepSeconds(sim, 0.40f);
            Assert.AreEqual(3, orbit.Swords, "Orbit shield must not launch against non-clashing LVL 0 dashes");

            // Attacking LVL 0 projectile (CollideWithAttacks = true) IS intercepted.
            vespa.Position = new Vector2(850f, 0f);
            var zeroProjParams = ProjectileParams.Linear(48f, level: 0, destroyOnHit: true);
            zeroProjParams.CollideWithAttacks = true;
            var zeroProj = sim.LaunchProjectile(vespa, vespa.Abilities[qSlot], new Vector2(-1f, 0f), 900f, 1400f, 2f,
                zeroProjParams, origin: new Vector2(700f, 0f));
            StepSeconds(sim, 0.45f);
            bool zeroProjAlive = false;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i] == zeroProj) { zeroProjAlive = true; break; }
            Assert.IsFalse(zeroProjAlive, "Orbit shield must intercept attacking LVL 0 projectiles");
            Assert.AreEqual(2, orbit.Swords, "Orbit shield should spend 1 sword against attacking LVL 0 projectile");
        }

        [Test]
        public void CanReceiveItem_NonProjectedFalseWhenFullAndOnlyMatchingStackIsProjected()
        {
            var (sim, hero, _, _, _, _, _) = SpawnShiro(Loadouts.Ikki);

            Assert.IsTrue(sim.GrantProjectedItem(hero, ItemId.WardObserver));
            for (int i = 1; i < ItemCatalog.TotalSlotCount; i++)
                Assert.IsTrue(sim.TryAddItem(hero, ItemId.GuardCharm));
            Assert.AreEqual(-1, hero.FindOpenSlot(includeStash: true), "All 12 inventory + stash slots must be full");

            int projSlot = hero.FindItemSlot(ItemId.WardObserver);
            Assert.GreaterOrEqual(projSlot, 0);
            Assert.IsTrue(hero.Inventory[projSlot].Projected);

            Assert.IsTrue(sim.CanReceiveItem(hero, ItemId.WardObserver, projected: true),
                "Projected item can stack onto matching projected stack when all 12 slots are full");
            Assert.IsFalse(sim.CanReceiveItem(hero, ItemId.WardObserver, projected: false),
                "Non-projected item must return false when all 12 slots are full and only matching stack is Projected");
            Assert.IsFalse(sim.TryAddItem(hero, ItemId.WardObserver),
                "TryAddItem must agree with CanReceiveItem(projected: false)");

            // Stack cap uses ItemCatalog.MaxStackCharges instead of hardcoded 99.
            hero.inventory[projSlot].Charges = 100;
            Assert.IsTrue(sim.CanReceiveItem(hero, ItemId.WardObserver, projected: true),
                "Stackable item above 99 charges must still fit under ItemCatalog.MaxStackCharges");
            hero.inventory[projSlot].Charges = ItemCatalog.MaxStackCharges(ItemId.WardObserver);
            Assert.IsFalse(sim.CanReceiveItem(hero, ItemId.WardObserver, projected: true),
                "Full stack at MaxStackCharges with no open slots must return false");
        }

        [Test]
        public void BlackMarketGuard_IsForbiddenFromShiroProjection()
        {
            var (sim, hero, master, _, proj, _, rSlot) = SpawnShiro(Loadouts.Ikki);
            master.MasterUpgraded = true;
            master.MasterMaxMana = 5;
            master.MasterMana = 5;
            ShiroEvolution.Sync(sim, master);

            Assert.IsTrue(ItemCatalog.IsProjectionForbidden(ItemId.BlackMarketGuard));
            Assert.IsFalse(proj.IsProjectableItem(hero, ItemId.BlackMarketGuard),
                "BlackMarketGuard must not be projectable via Master Shirou");
            Assert.IsFalse(proj.CanStartProjection(sim, master, ItemId.BlackMarketGuard, out string reason));
            Assert.AreEqual("НЕДОСТУПНО", reason);
            Assert.IsFalse(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.BlackMarketGuard).WithMaster(true)),
                "Casting Shirou Projection on BlackMarketGuard must be rejected");

            Assert.IsTrue(ItemCatalog.IsProjectionForbidden(ItemId.CraftBeer));
            Assert.IsFalse(proj.IsProjectableItem(hero, ItemId.CraftBeer),
                "CraftBeer must not be projectable via Master Shirou");
            Assert.IsFalse(proj.CanStartProjection(sim, master, ItemId.CraftBeer, out string beerReason));
            Assert.AreEqual("НЕДОСТУПНО", beerReason);
            Assert.IsFalse(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.CraftBeer).WithMaster(true)),
                "Casting Shirou Projection on CraftBeer must be rejected");

            Assert.IsTrue(ItemCatalog.IsProjectionForbidden(ItemId.Contract));
            Assert.IsFalse(proj.IsProjectableItem(hero, ItemId.Contract),
                "Contract must not be projectable via Master Shirou");
            Assert.IsFalse(proj.CanStartProjection(sim, master, ItemId.Contract, out string contractReason));
            Assert.AreEqual("НЕДОСТУПНО", contractReason);
            Assert.IsFalse(sim.Apply(hero, Order.CastLine(rSlot, default, (int)ItemId.Contract).WithMaster(true)),
                "Casting Shirou Projection on Contract must be rejected");
        }

        [Test]
        public void BlackMarketProjection_RequiresMasterUpgrade_AndProjectedUsablesBreakAfterSingleUseWithEvent()
        {
            var (sim, hero, master, _, proj, _, rSlot) = SpawnShiro(Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 3000f, 300f, Loadouts.Proto);
            master.MasterMaxMana = 5;
            master.MasterMana = 5;
            ShiroEvolution.Sync(sim, master);

            // 1) Without Master Upgrade, all Black Market exclusives are locked while Base Shop items remain craftable.
            Assert.IsFalse(master.MasterUpgraded);
            Assert.IsTrue(proj.CanStartProjection(sim, master, ItemId.GuardCharm, out _), "Base shop projection stays unlocked without upgrade");
            foreach (var bmItem in new[] { ItemId.DanteClock, ItemId.FatePig, ItemId.BlinkDagger, ItemId.Strashilka, ItemId.BigBob, ItemId.Squash })
            {
                Assert.IsFalse(proj.CanStartProjection(sim, master, bmItem, out string reason), $"{bmItem} must require Master Upgrade");
                Assert.AreEqual("НУЖНО УЛУЧШЕНИЕ", reason);
                Assert.IsFalse(sim.Apply(hero, Order.CastLine(rSlot, default, (int)bmItem).WithMaster(true)),
                    $"Casting projection on {bmItem} without Master Upgrade must fail");
            }

            // 2) With Master Upgrade, Black Market items unlock for projection.
            master.MasterUpgraded = true;
            ShiroEvolution.Sync(sim, master);
            Assert.IsTrue(proj.CanStartProjection(sim, master, ItemId.DanteClock, out _));
            Assert.IsTrue(proj.CanStartProjection(sim, master, ItemId.BlinkDagger, out _));

            // 3) Projected Dante's Clock starts with 1 charge, breaks on 1st use with SimEventKind.ItemBroken, keeps 180 s CD, and still revives!
            Assert.IsTrue(sim.GrantProjectedItem(hero, ItemId.DanteClock));
            int clockSlot = hero.FindItemSlot(ItemId.DanteClock);
            Assert.GreaterOrEqual(clockSlot, 0);
            Assert.IsTrue(hero.Inventory[clockSlot].Projected);
            Assert.AreEqual(1, hero.Inventory[clockSlot].Charges, "Projected Dante's Clock must have 1 charge");

            Assert.IsTrue(sim.Apply(hero, Order.UseItem(clockSlot)));
            Assert.IsTrue(hero.Inventory[clockSlot].IsEmpty, "Projected Dante's Clock must shatter and disappear after 1 use");
            Assert.IsNotNull(DanteClockModifier.Of(hero), "Projected Dante's Clock must still apply its 5 s rewind buff");

            bool sawClockBreak = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.ItemBroken && sim.Events[i].UnitId == hero.Id && sim.Events[i].AbilityIndex == (int)ItemId.DanteClock)
                    sawClockBreak = true;
            Assert.IsTrue(sawClockBreak, "Using a projected Black Market item must emit SimEventKind.ItemBroken");

            // Snapshot round-trip preserves SimEventKind.ItemBroken cleanly.
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new System.IO.MemoryStream())
            {
                using (var bw = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(bw);
                ms.Position = 0;
                using (var br = new System.IO.BinaryReader(ms)) mirror.ReadState(br);
            }
            bool mirrorSawBreak = false;
            for (int i = 0; i < mirror.Events.Count; i++)
                if (mirror.Events[i].Kind == SimEventKind.ItemBroken && mirror.Events[i].AbilityIndex == (int)ItemId.DanteClock)
                    mirrorSawBreak = true;
            Assert.IsTrue(mirrorSawBreak, "Snapshot must round-trip SimEventKind.ItemBroken");

            // Hero dies during the 5 s window -> Dante's Clock still revives hero even though the item broke on activation!
            sim.ApplyDamage(enemy, hero, 5000f, isDirect: true);
            Assert.IsFalse(hero.IsAlive);
            StepSeconds(sim, ItemCatalog.DanteClockDuration + 0.1f);
            Assert.IsTrue(hero.IsAlive, "Broken projected Dante's Clock must still complete its revival");

            // 4) Real (non-projected) Dante's Clock stays reusable (Charges == 0) and does NOT break on use.
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.DanteClock));
            int realSlot = hero.FindItemSlot(ItemId.DanteClock);
            Assert.AreEqual(0, hero.Inventory[realSlot].Charges);
            Assert.Greater(hero.Inventory[realSlot].CooldownRemaining, 170f, "Hero 180 s Dante Clock CD persists after broken projection");
            StepSeconds(sim, 180f);
            int prevBreakCount = 0;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.ItemBroken) prevBreakCount++;
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(realSlot)));
            Assert.AreEqual(ItemId.DanteClock, hero.Inventory[realSlot].Id, "Non-projected Dante's Clock must remain in inventory");
            int afterBreakCount = 0;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.ItemBroken) afterBreakCount++;
            Assert.AreEqual(prevBreakCount, afterBreakCount, "Non-projected Dante's Clock must not emit ItemBroken");
        }
    }
}
