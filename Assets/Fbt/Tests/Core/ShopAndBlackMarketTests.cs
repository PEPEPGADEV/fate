using System.IO;
using Fbt.Vfx;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;
using Vector2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public sealed class ShopAndBlackMarketTests
    {
        const string HeroRoot = "Assets/Data/Resources/npc/heroes/";
        const string MasterRoot = "Assets/Data/Resources/npc/masters/";
        const string ItemRoot = "Assets/Data/Resources/npc/items/";
        const string VfxRoot = "Assets/Art/Vfx/Resources/vfx/";

        Simulation sim;

        [OneTimeSetUp]
        public static void LoadAllData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static byte[] Snapshot(Simulation s)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) s.ReadState(r);
        }

        (Unit hero, Unit master) SpawnPair(int team, Vector2 pos, string heroLoadout, string masterLoadout, float maxHp = 2000f)
        {
            var hero = sim.Spawn(team, pos, maxHp, 300f, heroLoadout);
            var master = sim.SpawnMaster(hero, masterLoadout);
            return (hero, master);
        }

        [Test]
        public void BaseShop_EnforcesZone_Gold_AndWardStacking()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.AreEqual(3125, ikki.Gold, "Kiritsugu grants +25% round gold (2500 -> 3125)");
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver));
            Assert.AreEqual(625, ikki.Gold, "Observer Ward costs 2500");
            Assert.AreEqual(1, ikki.Inventory[0].Charges);

            // Second observer stacks into slot 0.
            ikki.Gold = 5000;
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver));
            Assert.AreEqual(2500, ikki.Gold);
            Assert.AreEqual(2, ikki.Inventory[0].Charges);
            Assert.IsTrue(ikki.Inventory[1].IsEmpty);

            // Away from both bases: non-consumables fail, while all 6 consumables (Wards, Dust, Beer, PigBricks) cost 1.5x.
            ikki.Gold = 20000;
            sim.IssueMove(ikki, Vector2.Zero);
            Run(4.0);
            Assert.IsFalse(sim.IsInBaseShop(ikki));
            Assert.IsFalse(sim.IsInOwnBase(ikki));
            Assert.IsFalse(sim.IsInEnemyBase(ikki));
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.GuardCharm));
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.VanishStep));
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.TohsakaTokiomi));
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.Bat));
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.Kawarimi));
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver));
            Assert.AreEqual(3, ikki.Inventory[0].Charges);
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardSentry));
            Assert.IsTrue(ikki.HasItem(ItemId.WardSentry));
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.DustOfAppearance));
            Assert.IsTrue(ikki.HasItem(ItemId.DustOfAppearance));
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.TeterivBeer));
            Assert.IsTrue(ikki.HasItem(ItemId.TeterivBeer));
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.PigBrick));
            Assert.IsTrue(ikki.HasItem(ItemId.PigBrick));
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.PigBrickPoint));
            Assert.IsTrue(ikki.HasItem(ItemId.PigBrickPoint));
            Assert.AreEqual(20000 - 3750 - 1125 - 750 - 750 - 1500 - 900, ikki.Gold);
        }

        [Test]
        public void BaseShop_Remote15x_MainInventoryOnly_EnemyBase1xAndSell_OwnBaseStashOnly()
        {
            var s0 = new Vector2(-3000f, 0f);
            var s1 = new Vector2(3000f, 0f);
            var (ikki, rin) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Rin);
            var (lei, _) = SpawnPair(0, s0, Loadouts.LeiHeng, Loadouts.Kiritsugu);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);

            // Place an item in Ikki's stash while on own base (slot 6) so we can verify stash lock outside own base.
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.TeterivBeer, preferMain: false));
            Assert.AreEqual(ItemId.TeterivBeer, ikki.Inventory[ItemCatalog.MainSlotCount].Id);

            // Fill all 6 main inventory slots: slot 0 is ZelretchSword (Rin), slots 1..4 GuardCharm, slot 5 WardObserver x1.
            for (int i = 0; i < 4; i++) Assert.IsTrue(sim.TryAddItem(ikki, ItemId.GuardCharm, preferMain: true));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardObserver, preferMain: true));
            Assert.AreEqual(-1, ikki.FindOpenSlot(includeStash: false), "All 6 main slots must be occupied");
            int obsSlot = ikki.FindItemSlot(ItemId.WardObserver);
            Assert.Less(obsSlot, ItemCatalog.MainSlotCount);

            // Move outside both bases.
            ikki.Position = Vector2.Zero;
            lei.Position = Vector2.Zero;
            Assert.IsFalse(sim.IsInOwnBase(ikki));
            Assert.IsFalse(sim.IsInEnemyBase(ikki));
            Assert.IsFalse(sim.IsInBaseShop(ikki));

            // 1. Outside base with full main inventory:
            //    - New consumable (PigBrick) cannot overflow into stash.
            //    - Consumable that only has a stack in STASH (TeterivBeer at slot 6) CANNOT stack into stash from outside base.
            //    - Consumable that ALREADY has a stack in MAIN inventory (WardObserver) CAN stack at 1.5x.
            //    - Relic and Master services are blocked outside base.
            ikki.Gold = 50000;
            Assert.IsFalse(sim.CanReceiveItem(ikki, ItemId.PigBrick, projected: false, allowStash: false));
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.PigBrick), "Full main inventory blocks buying new consumable outside base");
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.TeterivBeer), "Must never stack into stash from outside base");
            Assert.AreEqual(1, ikki.Inventory[ItemCatalog.MainSlotCount].Charges);
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver), "Stacking into existing main-inventory slot succeeds outside base");
            Assert.AreEqual(2, ikki.Inventory[obsSlot].Charges);
            Assert.AreEqual(50000 - 3750, ikki.Gold);
            Assert.IsFalse(sim.BuyHeroRelic(ikki), "Relic cannot be bought outside base");
            rin.MasterMana = 1;
            rin.Abilities[2].CooldownRemaining = 10f;
            Assert.IsFalse(sim.BuyMasterSeal(ikki), "Master seal cannot be bought outside base");
            Assert.IsFalse(sim.RefreshMasterSeals(ikki), "Master seal refresh cannot be bought outside base");

            // Lei Heng The Thumb (-20%) combines cleanly with 1.5x outside base (0.8 * 1.5 = 1.2x).
            sim.AddTalentCurrency(lei, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lei, LeiHengTalents.TheThumb));
            Assert.AreEqual(1200, sim.GetBaseShopItemCost(lei, ItemId.PigBrick));
            Assert.AreEqual(720, sim.GetBaseShopItemCost(lei, ItemId.PigBrickPoint));
            Assert.AreEqual(3000, sim.GetBaseShopItemCost(lei, ItemId.WardObserver));
            Assert.AreEqual(900, sim.GetBaseShopItemCost(lei, ItemId.WardSentry));
            Assert.AreEqual(600, sim.GetBaseShopItemCost(lei, ItemId.DustOfAppearance));
            Assert.AreEqual(600, sim.GetBaseShopItemCost(lei, ItemId.TeterivBeer));

            // Free 1 main slot via DiscardItem outside base -> now remote consumable buy succeeds at 1.5x into that main slot.
            int guardSlot = ikki.FindItemSlot(ItemId.GuardCharm);
            Assert.IsTrue(sim.DiscardItem(ikki, guardSlot));
            int goldBeforeBrick = ikki.Gold;
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.PigBrick));
            Assert.AreEqual(goldBeforeBrick - 1500, ikki.Gold);
            int brickSlot = ikki.FindItemSlot(ItemId.PigBrick);
            Assert.Less(brickSlot, ItemCatalog.MainSlotCount, "Remote purchase must land in main inventory");

            // 2. Enemy base: 1x pricing for all shop items, Relic & Master services; main-slot selling works;
            //    stash stays completely inaccessible (no transfer, no swap, no sell, no discard, no stash overflow).
            ikki.Position = s1;
            Assert.IsFalse(sim.IsInOwnBase(ikki));
            Assert.IsTrue(sim.IsInEnemyBase(ikki));
            Assert.IsTrue(sim.IsInBaseShop(ikki));

            // Full main inventory on enemy base blocks buying non-stacked items (no overflow into home stash).
            Assert.AreEqual(-1, ikki.FindOpenSlot(includeStash: false));
            Assert.IsFalse(sim.BuyShopItem(ikki, ItemId.VanishStep), "Enemy base must not overflow into home stash");
            Assert.IsFalse(sim.BuyHeroRelic(ikki), "Relic on enemy base requires empty main slot");
            Assert.IsFalse(sim.TransferStashToInventory(ikki), "Cannot retrieve stash on enemy base");
            Assert.IsFalse(sim.SwapItemSlots(ikki, brickSlot, ItemCatalog.MainSlotCount), "Cannot swap with stash on enemy base");
            Assert.AreEqual(0, sim.GetSellRefund(ikki, ItemCatalog.MainSlotCount), "Cannot sell stash item on enemy base");
            Assert.IsFalse(sim.SellItem(ikki, ItemCatalog.MainSlotCount));
            Assert.IsFalse(sim.DiscardItem(ikki, ItemCatalog.MainSlotCount), "Cannot discard stash item on enemy base");

            // Wait past 10s grace so remotely bought PigBrick (paid 1500) sells on enemy base for 50% of 1x base cost (500, NOT 750).
            Run(RoundState.SellGraceDuration + 0.5);
            Assert.AreEqual(500, sim.GetSellRefund(ikki, brickSlot), "Post-grace sell must pay 50% of 1x base cost");
            int goldBeforeEnemySell = ikki.Gold;
            Assert.IsTrue(sim.SellItem(ikki, brickSlot));
            Assert.AreEqual(goldBeforeEnemySell + 500, ikki.Gold);

            // With an empty main slot on enemy base, buying permanent items, consumables, Relic & Master services all work at 1x!
            int goldBeforeEnemyBuys = ikki.Gold;
            Assert.AreEqual(5000, sim.GetBaseShopItemCost(ikki, ItemId.VanishStep));
            Assert.AreEqual(1000, sim.GetBaseShopItemCost(ikki, ItemId.PigBrick));
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.VanishStep));
            Assert.AreEqual(goldBeforeEnemyBuys - 5000, ikki.Gold);
            Assert.IsTrue(sim.SellItem(ikki, ikki.FindItemSlot(ItemId.VanishStep)), "Grace undo on enemy base returns 100%");
            Assert.AreEqual(goldBeforeEnemyBuys, ikki.Gold);

            Assert.IsTrue(sim.BuyHeroRelic(ikki));
            Assert.AreEqual(goldBeforeEnemyBuys - ItemCatalog.RelicCost, ikki.Gold);
            rin.MasterMana = 1;
            rin.Abilities[2].CooldownRemaining = 15f;
            Assert.IsTrue(sim.BuyMasterSeal(ikki));
            Assert.IsTrue(sim.RefreshMasterSeals(ikki));
            Assert.AreEqual(goldBeforeEnemyBuys - ItemCatalog.RelicCost - RoundState.MasterSealShopCost - RoundState.MasterRefreshSealsCost, ikki.Gold);

            // 3. Own base: full stash access + buying with full main inventory overflows to stash at 1x.
            ikki.Position = s0;
            Assert.IsTrue(sim.IsInOwnBase(ikki));
            Assert.IsFalse(sim.IsInEnemyBase(ikki));
            Assert.IsTrue(sim.IsInBaseShop(ikki));
            Assert.AreEqual(-1, ikki.FindOpenSlot(includeStash: false));
            int goldBeforeOwnStashBuy = ikki.Gold;
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.VanishStep), "Own base allows overflow into stash");
            Assert.AreEqual(goldBeforeOwnStashBuy - 5000, ikki.Gold);
            Assert.GreaterOrEqual(ikki.FindItemSlot(ItemId.VanishStep), ItemCatalog.MainSlotCount);
            Assert.IsTrue(sim.SellItem(ikki, ItemCatalog.MainSlotCount), "Can sell stash item on own base");
            Assert.IsTrue(sim.DiscardItem(ikki, ikki.FindItemSlot(ItemId.VanishStep)), "Can discard stash item on own base");

            // 4. Mixed grace anti-exploit: buy 1 Ward on own base (2500), step out, buy 1 Ward remotely (3750) -> refund capped at min(2500, 3750).
            Assert.IsTrue(sim.DiscardItem(ikki, obsSlot));
            ikki.Gold = 10000;
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver)); // 2500
            ikki.Position = Vector2.Zero;
            Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.WardObserver)); // 3750
            Assert.AreEqual(10000 - 2500 - 3750, ikki.Gold);
            ikki.Position = s0;
            int mixedObsSlot = ikki.FindItemSlot(ItemId.WardObserver);
            Assert.AreEqual(5000, sim.GetSellRefund(ikki, mixedObsSlot, wholeStack: true), "Mixed base+remote grace stack must never refund more than paid");
        }

        [Test]
        public void BaseShop_MasterSealPurchaseAndCooldownRefresh_EnforceZoneGoldLimitsAndSkipManaRestore()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, rin) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Rin);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.AreEqual(RoundState.MasterSealShopCost, sim.GetMasterSealShopCost(ikki));
            Assert.AreEqual(RoundState.MasterRefreshSealsCost, sim.GetMasterRefreshSealsCost(ikki));

            // Full seals -> cannot buy +1 seal; no MasterAbilityBase on CD -> cannot refresh even though ManaRestore is ticking.
            ikki.Gold = 20000;
            var manaRestore = ManaRestoreAbility.Of(rin);
            Assert.Greater(manaRestore.CooldownRemaining, 1f);
            Assert.IsFalse(sim.BuyMasterSeal(ikki), "Cannot buy seal when already at max");
            Assert.IsFalse(sim.RefreshMasterSeals(ikki), "Cannot refresh when only passive ManaRestoreAbility is ticking");

            // Cast Seal E (index 2) and Rin F (index 4) so seals drop and master abilities enter cooldown.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero).WithMaster()));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, new Vector2(-1000f, 0f)).WithMaster()));
            Run(0.35);
            int manaAfterCast = rin.MasterMana;
            Assert.Less(manaAfterCast, rin.MasterMaxMana);
            Assert.Greater(rin.Abilities[2].CooldownRemaining, 1f);
            Assert.Greater(rin.Abilities[4].CooldownRemaining, 1f);

            // Buy +1 Command Seal (3000g).
            Assert.IsTrue(sim.BuyMasterSeal(ikki));
            Assert.AreEqual(manaAfterCast + 1, rin.MasterMana);
            Assert.AreEqual(20000 - RoundState.MasterSealShopCost, ikki.Gold);

            // Refresh basic Master Command Seal (Q/W/E/D) CDs (5000g), leaving unique Master abilities (F/R) and ManaRestoreAbility untouched.
            float restoreBefore = manaRestore.CooldownRemaining;
            float rinFBefore = rin.Abilities[4].CooldownRemaining;
            Assert.IsTrue(sim.RefreshMasterSeals(ikki));
            Assert.AreEqual(0f, rin.Abilities[2].CooldownRemaining, 1e-4f);
            Assert.AreEqual(rinFBefore, rin.Abilities[4].CooldownRemaining, 1e-4f, "Refresh must NOT reset unique Master abilities (F/R)");
            Assert.AreEqual(restoreBefore, manaRestore.CooldownRemaining, 1e-4f, "Refresh must never reset passive ManaRestoreAbility");
            Assert.AreEqual(20000 - RoundState.MasterSealShopCost - RoundState.MasterRefreshSealsCost, ikki.Gold);
            Assert.IsFalse(sim.RefreshMasterSeals(ikki), "Cannot refresh when only unique Master abilities (F/R) are on cooldown");

            // Outside base shop, both purchases fail even with gold and missing seals/CDs.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vector2.Zero).WithMaster()));
            ikki.Position = Vector2.Zero;
            Assert.IsFalse(sim.IsInBaseShop(ikki));
            Assert.IsFalse(sim.BuyMasterSeal(ikki));
            Assert.IsFalse(sim.RefreshMasterSeals(ikki));
        }

        [Test]
        public void PigBrick_And_PigBrickPoint_DealDamage_Stun_Knockback_AndShareCooldown()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(400f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.PigBrick);
            sim.TryAddItem(ikki, ItemId.PigBrickPoint);

            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, enemy.Position, enemy.Id)));
            Assert.AreEqual(5, ikki.Inventory[0].Charges);
            Assert.Greater(ikki.Inventory[0].CooldownRemaining, 14f);
            Assert.Greater(ikki.Inventory[1].CooldownRemaining, 14f, "pig_brick and pig_brick_point share cooldown");

            float hpBefore = enemy.Health;
            Run(0.6);
            Assert.Less(enemy.Health, hpBefore);
            Assert.IsTrue(enemy.IsStunned);
            Assert.Greater(enemy.Position.X, 405f, "Pig brick knocks target back along flight direction");

            // Point variant flies as linear skillshot once cooldown expires.
            Run(15.2);
            float hpBefore2 = enemy.Health;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(1, enemy.Position)));
            Assert.AreEqual(5, ikki.Inventory[1].Charges);
            Run(0.6);
            Assert.Less(enemy.Health, hpBefore2);
        }

        [Test]
        public void GuardCharm_IsPersistent_CoexistsWithSkillDefense_AndDoesNotBreakOnPierce()
        {
            var (ikki, ilya) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Ilyasviel);
            sim.TryAddItem(ikki, ItemId.GuardCharm);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));

            // LVL 1 attack blocked from any direction (360°).
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 1, Vector2.UnitX, Vector2.Zero, false, out _));
            // LVL 2 pierces, but persistent Guard Charm stays active and still blocks subsequent LVL 1 attacks!
            Assert.AreEqual(DefenseResult.Pierced, sim.ResolveDefense(ikki, 2, Vector2.UnitX, Vector2.Zero, false, out _));
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 1, -Vector2.UnitX, Vector2.Zero, false, out _));

            // Regular skill defense coexists without replacing Guard Charm.
            sim.ApplyDefense(ikki, ikki, 2, 1f, 120f, ParryKind.None);
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 2, -Vector2.UnitX, Vector2.Zero, false, out _));
            // Piercing regular defense with LVL 3 removes regular defense, leaving persistent Guard Charm intact.
            Assert.AreEqual(DefenseResult.Pierced, sim.ResolveDefense(ikki, 3, -Vector2.UnitX, Vector2.Zero, false, out _));
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 1, -Vector2.UnitX, Vector2.Zero, false, out _));

            // Ilyasviel blessing no longer affects items: Guard Charm stays LVL 1 (pierced by LVL 2, blocks LVL 1).
            Run(20.5);
            sim.ApplyModifier<IlyasvielBlessingModifier>(ikki, ilya, 10f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.AreEqual(DefenseResult.Pierced, sim.ResolveDefense(ikki, 2, Vector2.UnitX, Vector2.Zero, false, out _),
                "Ilyasviel blessing must not boost Guard Charm above LVL 1");
            Assert.AreEqual(DefenseResult.Blocked, sim.ResolveDefense(ikki, 1, Vector2.UnitX, Vector2.Zero, false, out _),
                "Guard Charm still blocks LVL 1 attacks");
        }

        [Test]
        public void VanishStep_FadesThenHidesAndTeleports_EvenWithUpgradedIlyasviel()
        {
            var (ikki, ilya) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Ilyasviel);
            var (enemy, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.VanishStep);

            // Base: 1.0s fade delay before hiding + 500u clamped teleport.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(1000f, 0f))));
            Assert.IsFalse(ikki.IsHiddenByItem);
            Run(0.5);
            Assert.IsFalse(ikki.IsHiddenByItem);
            Run(0.55);
            Assert.IsTrue(ikki.IsHiddenByItem);
            Assert.IsFalse(ikki.IsTargetable);
            Assert.AreEqual(500f, ikki.Position.X, 1f);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ikki, 500f), "Hidden hero is invulnerable");

            Run(2.1);
            Assert.IsFalse(ikki.IsHiddenByItem);
            Assert.IsTrue(ikki.IsTargetable);

            // Upgraded Ilyasviel no longer makes Vanish Step instant: still waits 1.0s fade delay.
            ilya.MasterUpgraded = true;
            Run(ItemCatalog.VanishStepCooldown + 0.5f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(1000f, 0f))));
            Assert.IsFalse(ikki.IsHiddenByItem, "VanishStep must not be instant with Upgraded Ilyasviel");
            Run(0.5);
            Assert.IsFalse(ikki.IsHiddenByItem);
            Run(0.55);
            Assert.IsTrue(ikki.IsHiddenByItem);
            Assert.AreEqual(1000f, ikki.Position.X, 1f);
        }

        [Test]
        public void ReactionCharms_DispelAndTrigger_ShareCooldown_AndBlackMarketGuardUpgradesCharms()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            sim.TryAddItem(ikki, ItemId.TohsakaTokiomi);
            sim.TryAddItem(ikki, ItemId.Bat);
            sim.TryAddItem(ikki, ItemId.Kawarimi);

            // Activate Tohsaka Tokiomi -> all 3 reaction charms enter shared 20s cooldown.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.Greater(ikki.Inventory[1].CooldownRemaining, 19f);
            Assert.Greater(ikki.Inventory[2].CooldownRemaining, 19f);

            // Damage <= 75 does not trigger.
            sim.ApplyDamage(enemy, ikki, 50f);
            Run(0.1);
            Assert.IsFalse(enemy.IsStunned);

            // Damage > 75 + stun triggers dispel + 350u enemy stun on next frame (without Black Market Guard, no heal/MR buff).
            sim.ApplyDamage(enemy, ikki, 100f);
            sim.ApplyModifier<StunModifier>(ikki, enemy, 2f);
            Assert.IsTrue(ikki.IsStunned);
            Run(0.06);
            Assert.IsFalse(ikki.IsStunned, "Reaction charm basic dispel clears stun");
            Assert.IsTrue(enemy.IsStunned, "Tohsaka Tokiomi stuns enemies within 350u");
            Assert.IsNull(TohsakaGuardBuffModifier.Of(ikki));

            // Base Kawarimi (without Black Market Guard) blinks 600..900u, clears knockback, and grants 1.5s base stealth.
            Run(21.0);
            var baseStartPos = ikki.Position;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(2)));
            sim.ApplyDamage(enemy, ikki, 120f);
            sim.ApplyKnockback(ikki, enemy, new Vector2(1f, 0f), 400f, 0.4f);
            Run(0.06);
            float baseBlinked = Vector2.Distance(baseStartPos, ikki.Position);
            Assert.GreaterOrEqual(baseBlinked, 599f);
            Assert.LessOrEqual(baseBlinked, 901f);
            Assert.IsNull(ikki.Knockback, "Kawarimi teleport must clear active knockback.");
            Assert.IsTrue(ikki.IsInvisible, "Base Kawarimi must grant short stealth.");
            Assert.IsNull(KawarimiStealthModifier.Of(ikki));
            Run(1.6);
            Assert.IsFalse(ikki.IsInvisible, "Base Kawarimi stealth must expire after 1.5s.");

            // With Black Market Guard: Bat no longer blocks pre-trigger stun, instead micro-stuns attacker (0.35s) + marks 5s vision + 1s recast.
            Run(21.0);
            Assert.IsTrue(sim.GiveBlackMarketLot(ikki, ItemId.BlackMarketGuard));
            Assert.IsTrue(ikki.HasBlackMarketGuard);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(1)));
            sim.ApplyDamage(enemy, ikki, 120f);
            sim.ApplyModifier<StunModifier>(ikki, enemy, 2f);
            Assert.IsTrue(ikki.IsStunned, "Reworked Black Market Guard no longer grants pre-trigger stun immunity");
            Run(0.06);
            Assert.IsFalse(ikki.IsStunned, "Reaction charm still dispels stun on trigger");
            Assert.AreEqual(enemy.Position.X + 100f, ikki.Position.X, 1f, "Bat teleports 100u behind attacker");
            Assert.IsTrue(enemy.IsStunned, "Upgraded Bat applies 0.35s micro-stun to attacker");
            Assert.IsNotNull(BatMarkModifier.Of(enemy), "Upgraded Bat marks attacker with 5s vision");
            Assert.IsNotNull(BatRecastModifier.Of(ikki), "Upgraded Bat grants recast window");

            // Kawarimi with Black Market Guard blinks 600..900u and grants 3.5s uncancelable stealth + 30% MS & vision.
            Run(21.0);
            var startPos = ikki.Position;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(2)));
            sim.ApplyDamage(enemy, ikki, 120f);
            Run(0.06);
            float blinked = Vector2.Distance(startPos, ikki.Position);
            Assert.GreaterOrEqual(blinked, 599f);
            Assert.LessOrEqual(blinked, 901f);
            Assert.IsNotNull(KawarimiStealthModifier.Of(ikki));
            Assert.IsTrue(ikki.IsInvisible);
        }

        [Test]
        public void Wards_ProvideSentryTrueSight_AndCanBeDestroyedByEnemyMeleeAttacks()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(300f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.WardSentry);
            sim.TryAddItem(enemy, ItemId.WardObserver);

            // Make enemy invisible: invisible to team 0 until Sentry is planted.
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 10f);
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, 0));

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(100f, 0f))));
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, 0), "Allied Sentry reveals invisible enemy within 1050u");
            Unit senWard = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Ward && sim.Units[i].Team == 0) senWard = sim.Units[i];
            Assert.IsNotNull(senWard);
            Assert.AreEqual(2f, senWard.Health, "Sentry Ward has 2 HP (2 hits)");

            // Enemy plants Observer Ward (3 HP) near Ikki; turning precedes planting.
            int obsSlot = enemy.FindItemSlot(ItemId.WardObserver);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(obsSlot, new Vector2(150f, 0f))));
            Assert.IsTrue(enemy.HasPendingItem, "Planting ward behind hero waits for turn");
            Run(0.2);
            Assert.IsFalse(enemy.HasPendingItem);
            Unit obsWard = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Ward && sim.Units[i].Team == 1) obsWard = sim.Units[i];
            Assert.IsNotNull(obsWard);
            Assert.AreEqual(3f, obsWard.Health, "Observer Ward has 3 HP (3 hits)");
            Assert.IsFalse(obsWard.IsTargetable, "Spell searches skip wards");

            // Attacking a ward plays the standard attack swing windup (HeroAttackPoint = 0.35s) before landing damage.
            Assert.IsTrue(sim.Apply(ikki, Order.AttackUnit(obsWard.Id, obsWard.Position)));
            Assert.AreEqual(Simulation.HeroAttackPoint, ikki.AttackSwingRemaining, 0.01f);
            Assert.AreEqual(sim.Tick, ikki.LastAttackTick);
            Assert.AreEqual(3f, obsWard.Health, "Damage lands after HeroAttackPoint swing windup");
            Run(0.4);
            Assert.AreEqual(2f, obsWard.Health, "First swing lands after 0.35s windup");
            Run(1.5);
            Assert.AreEqual(1f, obsWard.Health, "Second swing lands after 1.5s hero attack interval");
            Run(1.5);
            Assert.IsFalse(obsWard.IsAlive, "Third melee swing destroys Observer Ward");
            Assert.AreEqual(-1, ikki.AttackWardId);

            // Enemy destroys allied Sentry Ward in 2 melee swings.
            enemy.Position = senWard.Position + new Vector2(100f, 0f);
            Assert.IsTrue(sim.Apply(enemy, Order.AttackUnit(senWard.Id, senWard.Position)));
            Assert.AreEqual(2f, senWard.Health);
            Run(0.4);
            Assert.AreEqual(1f, senWard.Health);
            Run(1.5);
            Assert.IsFalse(senWard.IsAlive, "Second melee swing destroys Sentry Ward");
        }

        [Test]
        public void Wards_ExpireOnLifetimeEnd_AndDespawnAtRoundEnd()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(300f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(new Vector2(-400f, 0f), new Vector2(400f, 0f), startRoundImmediately: true, buyTime: 0f);
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardObserver));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardSentry));

            int obsSlot = ikki.FindItemSlot(ItemId.WardObserver);
            int senSlot = ikki.FindItemSlot(ItemId.WardSentry);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(obsSlot, ikki.Position + new Vector2(120f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(senSlot, ikki.Position + new Vector2(180f, 0f))));

            Unit obsWard = null, senWard = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.Kind != UnitKind.Ward) continue;
                if (u.Loadout == Loadouts.WardObserver) obsWard = u;
                else if (u.Loadout == Loadouts.WardSentry) senWard = u;
            }
            Assert.IsNotNull(obsWard);
            Assert.IsNotNull(senWard);
            var obsMod = WardModifier.Of(obsWard);
            var senMod = WardModifier.Of(senWard);
            Assert.IsNotNull(obsMod);
            Assert.IsNotNull(senMod);

            float obsStart = obsMod.Remaining;
            Run(2.0);
            Assert.Less(obsMod.Remaining, obsStart - 1.5f, "Ward lifetime ticks down over time");
            Assert.IsTrue(obsWard.IsAlive);

            // End of round must immediately remove all wards and their modifiers.
            sim.EndRound(winner: 0, RoundEndReason.Forced);
            Assert.IsFalse(obsWard.IsAlive, "Observer Ward must despawn at round end");
            Assert.IsFalse(senWard.IsAlive, "Sentry Ward must despawn at round end");
            Assert.IsNull(WardModifier.Of(obsWard), "Observer Ward modifier must be cleared at round end");
            Assert.IsNull(WardModifier.Of(senWard), "Sentry Ward modifier must be cleared at round end");

            // Next round: re-planted ward expires cleanly when its lifetime finishes.
            sim.Step();
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.WardObserver));
            int obsSlot2 = ikki.FindItemSlot(ItemId.WardObserver);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(obsSlot2, ikki.Position + new Vector2(120f, 0f))));
            Assert.IsTrue(obsWard.IsAlive, "Dead ward slot is cleanly reused in next round");
            var reusedMod = WardModifier.Of(obsWard);
            Assert.IsNotNull(reusedMod);
            reusedMod.Remaining = 0.25f;
            Run(0.35);
            Assert.IsFalse(obsWard.IsAlive, "Ward must die automatically when WardModifier expires");
            Assert.IsNull(WardModifier.Of(obsWard));
        }

        [Test]
        public void FatePig_IsAlwaysLevel3_ExplodesOnChargeEnd_AndReflectsWithoutExplodingOnParry()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(1200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            // Even with +1 CombatLevel buff (Vespa Mang stack), Fate Pig stays strictly LVL 3.
            var mang = sim.ApplyModifier<MangModifier>(ikki, ikki, 20f);
            mang.Stacks = 1;
            Assert.AreEqual(1, ikki.CombatLevelBonus);
            sim.TryAddItem(ikki, ItemId.FatePig);

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(1200f, 0f))));
            Assert.IsTrue(ikki.Inventory[0].IsEmpty, "Single-charge Fate Pig clears slot on launch");
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.AreEqual(3, sim.Projectiles[0].Params.Level, "Fate Pig must always be LVL 3");
            float enemyHp = enemy.Health;
            Run(3.1);
            Assert.Less(enemy.Health, enemyHp, "Fate Pig explodes at 3s charge");
            Assert.IsTrue(enemy.IsStunned);

            // Parrying Fate Pig reflects it cleanly without exploding.
            var (parryEnemy, _) = SpawnPair(1, new Vector2(300f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.FatePig);
            ikki.inventory[0].CooldownRemaining = 0f;
            sim.ApplyDefense(parryEnemy, parryEnemy, 3, 3f, 360f, ParryKind.Reflect);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(600f, 0f))));
            Run(0.6);
            Assert.AreEqual(parryEnemy.MaxHealth, parryEnemy.Health, 0.01f, "Parrying Fate Pig must NOT explode it");
            Assert.AreEqual(1, sim.Projectiles.Count, "Parried Fate Pig continues flying back");
            Assert.IsTrue(sim.Projectiles[0].Parried);
            Assert.Less(sim.Projectiles[0].Direction.X, 0f, "Parried Fate Pig reverses direction");
        }

        [Test]
        public void BlinkDagger_PurpleTier3000_Teleports700With1sInvis_ConsumesChargeWith15sCd_AndSurvivesDamage()
        {
            Assert.AreEqual(3000, ItemCatalog.Cost(ItemId.BlinkDagger));
            Assert.AreEqual(15f, ItemCatalog.BlinkDaggerCooldown, 0.01f);
            Assert.AreEqual(700f, ItemCatalog.BlinkDaggerRange, 0.01f);
            Assert.AreEqual(1f, ItemCatalog.BlinkDaggerInvisDuration, 0.01f);
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.BlinkDagger));

            var (hero, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(1500f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.BlinkDagger));
            Assert.IsTrue(sim.GiveBlackMarketLot(hero, ItemId.BlinkDagger));

            // Taking damage no longer removes Blink Dagger from main inventory.
            sim.ApplyDamage(enemy, hero, 50f);
            Assert.AreEqual(ItemId.BlinkDagger, hero.Inventory[0].Id, "Blink Dagger survives taking damage");
            Assert.AreEqual(ItemId.BlinkDagger, hero.Inventory[1].Id);

            // Use first dagger toward (1200, 0) -> clamps to 700, grants 1s invis, consumes slot 0, puts slot 1 on 15s CD.
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0, new Vector2(1200f, 0f))));
            Assert.AreEqual(700f, hero.Position.X, 1f);
            Assert.IsTrue(hero.IsInvisible, "Blink Dagger grants 1s invisibility");
            Assert.IsTrue(hero.Inventory[0].IsEmpty, "Blink Dagger disappears after use");
            Assert.AreEqual(ItemId.BlinkDagger, hero.Inventory[1].Id);
            Assert.AreEqual(15f, hero.Inventory[1].CooldownRemaining, 0.1f, "Duplicate Blink Dagger receives 15s CD");

            Run(1.1);
            Assert.IsFalse(hero.IsInvisible, "Blink Dagger invis expires after 1s");

            // Taking further damage still keeps remaining Blink Dagger intact.
            sim.ApplyDamage(enemy, hero, 50f);
            Assert.AreEqual(ItemId.BlinkDagger, hero.Inventory[1].Id, "Remaining Blink Dagger stays intact after damage");
        }

        [Test]
        public void DanteClock_RevivesDeadHero_CancelsDefeat_AndCanBeStronglyDispelled()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (zen, _) = SpawnPair(0, s0, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            var (ikki, _) = SpawnPair(1, s1, Loadouts.Ikki, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            var zd = ZenitsuD.Of(zen);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(0.5);
            float savedCharge = zd.StoredCharge;
            Assert.AreEqual(3.05f, savedCharge, 0.05f);
            sim.ApplyDamage(ikki, zen, zen.Health - 1200f);
            sim.TryAddItem(zen, ItemId.DanteClock);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(0)));
            Assert.IsTrue(zen.RoundRevivePending);

            // Spend charge (cast Q) and die -> round defeat timer must NOT start because RoundRevivePending is true.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, s0 + new Vector2(500f, 0f))));
            Assert.AreEqual(savedCharge - 3f, zd.StoredCharge, 0.05f);
            sim.ApplyDamage(ikki, zen, 5000f);
            Assert.IsFalse(zen.IsAlive);
            Assert.Less(sim.Rounds.DefeatRemaining0, 0f, "Dante Clock keeps team from starting defeat confirmation");

            // After 5 s, Zenitsu revives in place with 1200 HP and saved charge.
            Run(5.1);
            Assert.IsTrue(zen.IsAlive);
            Assert.AreEqual(1200f, zen.Health, 1f);
            Assert.AreEqual(savedCharge, zd.StoredCharge, 0.05f);
            Assert.IsFalse(zen.RoundRevivePending);

            // Basic buff dispel cancels Dante Clock without restoring HP (180 s cooldown, Purple tier, 10000 gold).
            Assert.AreEqual(180f, ItemCatalog.DanteClockCooldown, 0.01f);
            Assert.AreEqual(10000, ItemCatalog.Cost(ItemId.DanteClock), "Dante Clock cost must be 10000");
            bool inPurpleTier = false;
            foreach (var tier in BlackMarketState.TierDefinitions)
                if (tier.Tier == BlackMarketTier.Purple)
                    for (int i = 0; i < tier.Items.Count; i++)
                        if (tier.Items[i] == ItemId.DanteClock) inPurpleTier = true;
            Assert.IsTrue(inPurpleTier, "Dante Clock must be in BlackMarketTier.Purple");
            sim.Rounds.NoTimeLimit = true;
            Run(180.5);
            sim.Heal(zen, 300f);
            Assert.AreEqual(1500f, zen.Health, 1f);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(0)));
            sim.ApplyDamage(ikki, zen, 500f);
            sim.Dispel(zen, strong: false, buffs: true, debuffs: false);
            Assert.IsNull(DanteClockModifier.Of(zen));
            Assert.IsFalse(zen.RoundRevivePending);
            Run(5.1);
            Assert.AreEqual(1000f, zen.Health, 1f, "Dispelled Dante Clock restores nothing");
        }

        [Test]
        public void Strashilka_ArmsMine_StunsEnemy_AndSummonsHunterComboWithThrow()
        {
            Assert.AreEqual(12500, ItemCatalog.Cost(ItemId.Strashilka), "Strashilka cost must be 12500");
            Assert.AreEqual(0.5f, ItemCatalog.StrashilkaMinStunDuration, 1e-3f);
            Assert.AreEqual(4.5f, ItemCatalog.StrashilkaStunDuration, 1e-3f);
            Assert.AreEqual(20f, ItemCatalog.StrashilkaRampDuration, 1e-3f);

            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(600f, 0f), Loadouts.Zenitsu, Loadouts.Rin);

            // 1. Freshly planted mine triggered right away applies short scaled stun/revoke (~0.5s, far below 4.5s).
            sim.TryAddItem(ikki, ItemId.Strashilka);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(200f, 0f))));
            Assert.IsTrue(ikki.Inventory[0].IsEmpty);

            sim.IssueMove(enemy, new Vector2(220f, 0f));
            for (int i = 0; i < TestTime.Ticks(1.5f) && !enemy.IsStunned; i++) sim.Step();
            Assert.IsTrue(enemy.IsStunned, "Fresh mine must still apply brief stun");
            var freshRevoke = RevokeModifier.Of(enemy);
            Assert.IsNotNull(freshRevoke, "Fresh mine must still apply brief revoke");
            Assert.GreaterOrEqual(freshRevoke.Remaining, 0.45f);
            Assert.Less(freshRevoke.Remaining, 1.0f, "Fresh mine debuff must be much shorter than full 4.5s");

            // Let first mine/hunter clear and reset enemy outside trigger radius.
            Run(7.0);
            enemy.Position = new Vector2(1200f, 0f);
            enemy.MoveTarget = null;
            enemy.Knockback = null;
            enemy.Health = enemy.MaxHealth;
            enemy.modifiers.Clear();

            // 2. Mature mine (armed >= 20s) preserves ArmedElapsed across snapshot round-trip,
            //    applies full 4.5s stun/revoke, and lets hunter complete the 9-step combo + throw.
            sim.TryAddItem(ikki, ItemId.Strashilka);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(200f, 0f))));
            Run(10.0);
            Unit mineUnit = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Loadout == Loadouts.StrashilkaMine && sim.Units[i].IsAlive) mineUnit = sim.Units[i];
            Assert.IsNotNull(mineUnit);
            var mineAb = StrashilkaMineAbility.Of(mineUnit);
            Assert.AreEqual(10f, mineAb.ArmedElapsed, 0.25f);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            Assert.AreEqual(mineAb.ArmedElapsed, StrashilkaMineAbility.Of(mirror.GetUnit(mineUnit.Id)).ArmedElapsed, 1e-4f);

            Run(10.5);
            Assert.AreEqual(ItemCatalog.StrashilkaRampDuration, mineAb.ArmedElapsed, 1e-3f);
            Assert.AreEqual(4.5f, mineAb.CurrentStunDuration, 1e-3f);

            enemy.Position = new Vector2(600f, 0f);
            sim.IssueMove(enemy, new Vector2(220f, 0f));
            for (int i = 0; i < TestTime.Ticks(1.5f) && !enemy.IsStunned; i++) sim.Step();
            Assert.IsTrue(enemy.IsStunned, "Mature mine stuns enemy for 4.5s");
            var fullRevoke = RevokeModifier.Of(enemy);
            Assert.IsNotNull(fullRevoke, "Mature mine revokes seals");
            Assert.AreEqual(4.5f, fullRevoke.Remaining, 0.1f);

            // Hunter spawns 1800u behind and reaches victim in ~2.5s, then runs 9-step combo + 2.72s throw.
            float hpBeforeCombo = enemy.Health;
            var triggerPos = enemy.Position;
            Run(6.5);
            Assert.Less(enemy.Health, hpBeforeCombo - 200f, "Hunter combo deals 7x35 + 75 magic damage");
            Assert.Greater(Vector2.Distance(enemy.Position, triggerPos), 100f, "Hunter throw knocks victim away");
        }

        [Test]
        public void BlackMarket_RollsAuction_BidsRefundOutbid_SettlesLots_AndSurvivesSnapshotRoundTrip()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (p0, m0) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (p1, m1) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero);

            var bm = sim.Rounds.BlackMarket;
            Assert.IsTrue(bm.Open);
            Assert.Greater(bm.Lots.Count, 0);
            Assert.LessOrEqual(bm.Lots.Count, BlackMarketState.MaxLots);
            Assert.AreEqual(BlackMarketState.AuctionDuration, bm.Remaining, 0.05f);

            // Unupgraded Kiritsugu cannot bid.
            p0.Gold = 10000;
            p1.Gold = 10000;
            int lotIdx = bm.Lots.Count - 1;
            int startPrice = bm.Lots[lotIdx].StartPrice;
            Assert.IsFalse(sim.PlaceBlackMarketBid(p0, lotIdx, startPrice));

            // Upgrade both Kiritsugus -> bidding works with 250g step and instant refund on outbid.
            m0.MasterUpgraded = true;
            m1.MasterUpgraded = true;
            Assert.IsTrue(sim.PlaceBlackMarketBid(p0, lotIdx, startPrice));
            Assert.AreEqual(10000 - startPrice, p0.Gold);
            Assert.AreEqual(p0.Id, bm.Lots[lotIdx].LeaderUnitId);

            // Non-step-aligned bid rejected.
            Assert.IsFalse(sim.PlaceBlackMarketBid(p1, lotIdx, startPrice + 100));

            // Outbid by p1 refunds p0 immediately.
            int nextBid = startPrice + BlackMarketState.BidStep;
            Assert.IsTrue(sim.PlaceBlackMarketBid(p1, lotIdx, nextBid));
            Assert.AreEqual(10000, p0.Gold);
            Assert.AreEqual(10000 - nextBid, p1.Gold);
            Assert.AreEqual(p1.Id, bm.Lots[lotIdx].LeaderUnitId);

            // Snapshot round-trip preserves Black Market state cleanly.
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            Assert.IsTrue(mirror.Rounds.BlackMarket.Open);
            Assert.AreEqual(bm.Lots.Count, mirror.Rounds.BlackMarket.Lots.Count);
            Assert.AreEqual(p1.Id, mirror.Rounds.BlackMarket.Lots[lotIdx].LeaderUnitId);
            Assert.AreEqual(nextBid, mirror.Rounds.BlackMarket.Lots[lotIdx].Price);

            // Auction expires after 30s -> winner receives item and lot marks sold.
            var wonItem = bm.Lots[lotIdx].Item;
            Run(30.2);
            Assert.IsFalse(bm.Open);
            Assert.IsTrue(bm.Lots[lotIdx].Sold);
            Assert.IsTrue(wonItem == ItemId.BlackMarketGuard ? p1.HasBlackMarketGuard : p1.HasItem(wonItem));
        }

        [Test]
        public void BlackMarket_PityEscalatesRedAndPurpleChancesOnMiss_ResetsOnRoll_AndSurvivesSnapshot()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Kiritsugu);
            sim.StartMatch(s0, s1, Vector2.Zero);

            var bm = sim.Rounds.BlackMarket;
            bool sawRedMiss = false, sawRedHit = false, sawPurpleMiss = false, sawPurpleHit = false;
            bool verifiedSnapshotWithStreak = false;

            for (int round = 0; round < 60; round++)
            {
                int prevRed = bm.RedMissStreak;
                int prevPurple = bm.PurpleMissStreak;
                sim.StartBlackMarketAuction();

                bool hasRed = false, hasPurple = false;
                for (int i = 0; i < bm.Lots.Count; i++)
                {
                    if (bm.Lots[i].Tier == BlackMarketTier.Red) hasRed = true;
                    else if (bm.Lots[i].Tier == BlackMarketTier.Purple) hasPurple = true;
                }

                if (hasRed)
                {
                    sawRedHit = true;
                    Assert.AreEqual(0, bm.RedMissStreak, "Rolling a Red lot must reset RedMissStreak");
                    Assert.AreEqual(10, bm.EffectiveTierChancePercent(BlackMarketTier.Red));
                }
                else
                {
                    sawRedMiss = true;
                    Assert.AreEqual(prevRed + 1, bm.RedMissStreak, "Missing Red must increment RedMissStreak");
                    int expectedRedChance = System.Math.Min(100, 10 + bm.RedMissStreak * BlackMarketState.RedMissBonusPerRound);
                    Assert.AreEqual(expectedRedChance, bm.EffectiveTierChancePercent(BlackMarketTier.Red));
                    Assert.LessOrEqual(bm.RedMissStreak, 9, "Red must be guaranteed once chance hits 100%");
                }

                if (hasPurple)
                {
                    sawPurpleHit = true;
                    Assert.AreEqual(0, bm.PurpleMissStreak, "Rolling a Purple lot must reset PurpleMissStreak");
                    Assert.AreEqual(25, bm.EffectiveTierChancePercent(BlackMarketTier.Purple));
                }
                else
                {
                    sawPurpleMiss = true;
                    Assert.AreEqual(prevPurple + 1, bm.PurpleMissStreak, "Missing Purple must increment PurpleMissStreak");
                    int expectedPurpleChance = System.Math.Min(100, 25 + bm.PurpleMissStreak * BlackMarketState.PurpleMissBonusPerRound);
                    Assert.AreEqual(expectedPurpleChance, bm.EffectiveTierChancePercent(BlackMarketTier.Purple));
                    Assert.LessOrEqual(bm.PurpleMissStreak, 5, "Purple must be guaranteed once chance hits 100%");
                }

                if (!verifiedSnapshotWithStreak && (bm.RedMissStreak > 0 || bm.PurpleMissStreak > 0))
                {
                    var mirror = new Simulation(isAuthority: false);
                    Restore(mirror, Snapshot(sim));
                    Assert.AreEqual(bm.RedMissStreak, mirror.Rounds.BlackMarket.RedMissStreak);
                    Assert.AreEqual(bm.PurpleMissStreak, mirror.Rounds.BlackMarket.PurpleMissStreak);
                    Assert.AreEqual(bm.EffectiveTierChancePercent(BlackMarketTier.Red), mirror.Rounds.BlackMarket.EffectiveTierChancePercent(BlackMarketTier.Red));
                    Assert.AreEqual(bm.EffectiveTierChancePercent(BlackMarketTier.Purple), mirror.Rounds.BlackMarket.EffectiveTierChancePercent(BlackMarketTier.Purple));
                    verifiedSnapshotWithStreak = true;
                }
            }

            Assert.IsTrue(sawRedMiss && sawRedHit, "Test must cover both Red miss escalation and Red hit reset");
            Assert.IsTrue(sawPurpleMiss && sawPurpleHit, "Test must cover both Purple miss escalation and Purple hit reset");
            Assert.IsTrue(verifiedSnapshotWithStreak, "Snapshot must preserve non-zero miss streaks");

            // Fresh match reset clears both pity streaks.
            bm.Reset();
            Assert.AreEqual(0, bm.RedMissStreak);
            Assert.AreEqual(0, bm.PurpleMissStreak);
            Assert.AreEqual(10, bm.EffectiveTierChancePercent(BlackMarketTier.Red));
            Assert.AreEqual(25, bm.EffectiveTierChancePercent(BlackMarketTier.Purple));
        }

        [Test]
        public void ItemVfx_AllPortedEffectsParseAndStepWithoutErrors()
        {
            string[] roots =
            {
                "particles/main/items/pig_brick/pig_brick.vpcf",
                "particles/main/items/fate_pig/pig_fate.vpcf",
                "particles/valve/techies/techies_land_mine_explode.vpcf",
                "particles/valve/other/items_fx/immunity_sphere_buff.vpcf",
                "particles/main/items/tohsaka_tokiomi/tohsaka_tokiomi.vpcf",
                "particles/main/items/bat/phantom_assassin_phantom_strike_end.vpcf",
                "particles/main/items/kagebunshin/naruto_kagebunshin_poof.vpcf",
                "particles/main/items/dante_clock/shrine_recharge_timer.vpcf",
                "particles/main/items/strashilka/strashilka_bait.vpcf",
                "particles/valve/techies/techies_stasis_trap_explode.vpcf",
                "particles/main/vfx/vfx_hit_red.vpcf",
                "particles/main/items/strashilka/strashilka_realnostrashno.vpcf",
                "particles/main/emoji/bo_sinn.vpcf",
            };

            ParticleSystemDefinition Loader(string path)
            {
                string file = VfxRoot + path + ".txt";
                return File.Exists(file) ? new ParticleSystemDefinition(path, File.ReadAllText(file), Loader) : null;
            }

            foreach (var root in roots)
            {
                var def = Loader(root);
                Assert.IsNotNull(def, $"Missing vpcf {root}");
                var sys = new ParticleSystem(def, 42);
                sys.SetControlPointPosition(0, System.Numerics.Vector3.Zero);
                sys.SetControlPointPosition(1, new System.Numerics.Vector3(100f, 0f, 0f));
                sys.SetControlPointPosition(3, System.Numerics.Vector3.Zero);
                for (int i = 0; i < 10; i++) sys.Step(1f / 30f);
            }
        }

        [Test]
        public void IkkiMagicalDamage_And_PreResistanceReactionCharmThreshold()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (zen, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            Assert.Greater(zen.MagicResistance, 0f);

            // Ikki Q is Magical by default (reduced by MagicResistance), Pure with Yellow 2 BladeParry.
            float hp0 = zen.Health;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(0.4);
            Assert.AreEqual(hp0 - ikki.Agility * 1.86875f * (1f - zen.MagicResistance), zen.Health, 0.05f, "Ikki Q deals magical damage by default");
            Run(1.5); // Let Q's 1.25s stun expire before Zenitsu activates Tohsaka.

            // ReactionCharm threshold (300) checks pre-resistance damage: 350 raw magical -> 262.5 actual still triggers Tohsaka!
            sim.TryAddItem(zen, ItemId.TohsakaTokiomi);
            int tohsakaSlot = zen.FindItemSlot(ItemId.TohsakaTokiomi);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(tohsakaSlot, Vector2.Zero)));
            float hpBefore = zen.Health;
            float dealt = sim.ApplyMagicalDamage(ikki, zen, 350f);
            Assert.AreEqual(350f * (1f - zen.MagicResistance), dealt, 0.05f);
            Assert.Less(dealt, 300f, "Post-resistance damage is below 300");
            Assert.IsTrue(ReactionCharmModifier.Of(zen).Triggered, "Pre-resistance 350 >= 300 triggers ReactionCharm");
            Assert.AreEqual(hpBefore - dealt, zen.Health, 0.05f);
        }

        [Test]
        public void PigParticles_TrackVelocityAndFatePigGrowsWithChildren()
        {
            const string pigPath = "particles/main/items/fate_pig/pig_fate.vpcf";
            VfxClosureAuditHelper.AssertClosureTexturesAndFields(pigPath);
            var fate = VfxClosureAuditHelper.GetDefinition(pigPath);
            Assert.IsEmpty(fate.Unsupported);
            Assert.IsTrue(fate.HasModelRenderer);
            Assert.IsFalse(fate.NeedsMainThreadStep);
            var sys = new ParticleSystem(fate, 7);
            var pos = new System.Numerics.Vector3(0f, 0f, 160f);
            var dir = System.Numerics.Vector3.UnitX;
            sys.SetControlPoint(0, ControlPoint.At(pos));
            sys.SetControlPoint(1, ControlPoint.At(pos + dir * 700f));
            sys.SetControlPoint(2, ControlPoint.At(new System.Numerics.Vector3(700f, 0f, 0f)));
            sys.SetControlPoint(3, ControlPoint.At(pos));
            for (int f = 0; f < 180; f++)
            {
                pos += dir * (700f / 60f);
                sys.SetControlPoint(1, ControlPoint.At(pos + dir * 700f));
                sys.SetControlPoint(3, ControlPoint.At(pos));
                sys.Step(1f / 60f);
            }
            Assert.AreEqual(1, sys.Particles.Count);
            Assert.AreEqual(2100f, sys.Particles.Vectors(Field.Position)[0].X, 5f);
            Assert.AreEqual(160f, sys.Particles.Vectors(Field.Position)[0].Z, 0.1f);
            Assert.Greater(sys.Particles.Floats(Field.Radius)[0], 2.5f);
            Assert.Less(sys.Particles.Vectors(Field.Color)[0].Y, 0.05f);
            Assert.AreEqual(2, sys.Children.Count);
            Assert.Greater(sys.Children[0].Particles.Count, 0);
            Assert.AreEqual(3, sys.Children[1].Particles.Count);
            Assert.AreEqual(2100f, sys.Children[1].ControlPoint(0).Position.X, 5f);

            // Diagonal NW flight with a rotated CP1 (regression: AttractToControlPoint must not invert pull on rotated CPs).
            var nw = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(-1f, 1f, 0f));
            var nwLeft = new System.Numerics.Vector3(-nw.Y, nw.X, 0f);
            var nwPos = new System.Numerics.Vector3(0f, 0f, 160f);
            var nwSys = new ParticleSystem(fate, 11);
            nwSys.SetControlPoint(0, ControlPoint.At(nwPos));
            nwSys.SetControlPoint(2, ControlPoint.At(new System.Numerics.Vector3(600f, 0f, 0f)));
            for (int f = 0; f < 60; f++)
            {
                nwPos += nw * (600f / 60f);
                nwSys.SetControlPoint(1, new ControlPoint { Position = nwPos + nw * 160f, Forward = nw, Left = nwLeft, Up = System.Numerics.Vector3.UnitZ });
                nwSys.SetControlPoint(3, ControlPoint.At(nwPos));
                nwSys.Step(1f / 60f);
            }
            var actualNw = nwSys.Particles.Vectors(Field.Position)[0];
            Assert.AreEqual(nwPos.X, actualNw.X, 15f);
            Assert.AreEqual(nwPos.Y, actualNw.Y, 15f);
        }

        [Test]
        public void TargetedItems_RequireTurningBeforeCast_CancelOnStunOrMove_AndRoundTripSnapshot()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(-400f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.PigBrick);
            sim.TryAddItem(ikki, ItemId.GuardCharm);

            // Unit-target PigBrick behind hero queues a pending turn without firing or breaking invisibility.
            sim.ApplyModifier<InvisibleModifier>(ikki, ikki, 2f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, enemy.Position, enemy.Id)));
            Assert.IsTrue(ikki.HasPendingItem);
            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.AreEqual(0f, ikki.Inventory[0].CooldownRemaining);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.IsTrue(ikki.IsInvisible);

            Run(0.05);
            Assert.IsTrue(ikki.HasPendingItem, "Hero is still turning after 0.05s");
            Assert.AreEqual(0, sim.Projectiles.Count);

            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            var mIkki = mirror.GetUnit(ikki.Id);
            Assert.IsTrue(mIkki.HasPendingItem);
            Assert.AreEqual(0, mIkki.PendingItemSlot);
            Assert.AreEqual(ItemId.PigBrick, mIkki.PendingItemId);
            Assert.AreEqual(enemy.Id, mIkki.PendingItemTargetId);

            // Once turned within tolerance, PigBrick fires, consumes charge, starts cooldown, and breaks invisibility.
            Run(0.2);
            Assert.IsFalse(ikki.HasPendingItem);
            Assert.IsFalse(ikki.IsInvisible);
            Assert.AreEqual(5, ikki.Inventory[0].Charges);
            Assert.Greater(ikki.Inventory[0].CooldownRemaining, 14f);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Run(0.6);
            Assert.Less(enemy.Health, enemy.MaxHealth);
            Assert.IsTrue(enemy.IsStunned);

            // Immediate item (GuardCharm) still fires at once without clearing MoveTarget.
            Assert.IsTrue(sim.Apply(ikki, Order.Move(new Vector2(500f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(1)));
            Assert.IsFalse(ikki.HasPendingItem);
            Assert.IsNotNull(ikki.MoveTarget);
            Assert.Greater(ikki.Inventory[1].CooldownRemaining, 19f);

            // Point-target item turn cancels cleanly on Move, Stop, or Stun without spending charges or cooldown.
            var sim2 = new Simulation();
            var h = sim2.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var e2 = sim2.Spawn(1, new Vector2(-400f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim2.TryAddItem(h, ItemId.PigBrickPoint);

            Assert.IsTrue(sim2.Apply(h, Order.UseItem(0, e2.Position)));
            Assert.IsTrue(h.HasPendingItem);
            Assert.IsTrue(sim2.Apply(h, Order.Move(new Vector2(300f, 0f))));
            Assert.IsFalse(h.HasPendingItem);
            Assert.AreEqual(6, h.Inventory[0].Charges);
            Assert.AreEqual(0f, h.Inventory[0].CooldownRemaining);

            Assert.IsTrue(sim2.Apply(h, Order.UseItem(0, e2.Position)));
            Assert.IsTrue(h.HasPendingItem);
            Assert.IsTrue(sim2.Apply(h, Order.Stop()));
            Assert.IsFalse(h.HasPendingItem);
            Assert.AreEqual(6, h.Inventory[0].Charges);

            Assert.IsTrue(sim2.Apply(h, Order.UseItem(0, e2.Position)));
            Assert.IsTrue(h.HasPendingItem);
            sim2.ApplyModifier<StunModifier>(h, e2, 0.5f);
            sim2.Step();
            Assert.IsFalse(h.HasPendingItem);
            Assert.AreEqual(6, h.Inventory[0].Charges);
            Assert.AreEqual(0f, h.Inventory[0].CooldownRemaining);
        }

        [Test]
        public void VanishStep_FadeDelayInterruptedByStun_PaysCooldownAndDoesNotBlinkOrHide()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Ilyasviel);
            var (enemy, _) = SpawnPair(1, new Vector2(200f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.VanishStep);

            // Start 0.5s fade delay, then stun at 0.2s -> fade is cancelled, hero never hides or blinks.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(500f, 0f))));
            Assert.IsNotNull(VanishStepModifier.Of(ikki));
            Run(0.2);
            Assert.IsNotNull(VanishStepModifier.Of(ikki));
            Assert.IsFalse(ikki.IsHiddenByItem);

            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(ikki, enemy, 0.4f));
            Assert.IsNull(VanishStepModifier.Of(ikki), "Stun cancels VanishStep fade immediately");
            Assert.Greater(ikki.Inventory[0].CooldownRemaining, ItemCatalog.VanishStepCooldown - 2f);

            Run(0.6);
            Assert.IsFalse(ikki.IsHiddenByItem);
            Assert.AreEqual(0f, ikki.Position.X, 0.01f);

            // Protection blocks the stun so VanishStep finishes 1.0s fade normally.
            Run(ItemCatalog.VanishStepCooldown + 0.5f);
            sim.ApplyModifier<ProtectionModifier>(ikki, ikki, 5f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, new Vector2(500f, 0f))));
            Assert.IsNull(sim.ApplyModifier<StunModifier>(ikki, enemy, 1f));
            Run(1.1);
            Assert.IsTrue(ikki.IsHiddenByItem);
            Assert.AreEqual(500f, ikki.Position.X, 1f);
        }

        [Test]
        public void ZelretchSword_DoesNotRefreshAnotherZelretchSword()
        {
            var (ikki, rin) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Rin);
            rin.MasterUpgraded = true;
            int realSlot = ikki.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(realSlot, 0);

            // Add a second Zelretch Sword and another item on cooldown.
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.ZelretchSword, preferMain: true));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.GuardCharm, preferMain: true));
            int projSlot = -1;
            int charmSlot = ikki.FindItemSlot(ItemId.GuardCharm);
            for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
                if (s != realSlot && ikki.Inventory[s].Id == ItemId.ZelretchSword) { projSlot = s; break; }
            Assert.GreaterOrEqual(projSlot, 0);

            // Put GuardCharm on cooldown, use real Zelretch (puts real Zelretch on CD), then put GuardCharm on CD again.
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(charmSlot)));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(realSlot)));
            float realCdBefore = ikki.Inventory[realSlot].CooldownRemaining;
            Assert.Greater(realCdBefore, 10f);

            // Using projected Zelretch refreshes GuardCharm, but MUST NOT refresh the real Zelretch Sword!
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(charmSlot)));
            Assert.Greater(ikki.Inventory[charmSlot].CooldownRemaining, 10f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(projSlot)));
            Assert.AreEqual(0f, ikki.Inventory[charmSlot].CooldownRemaining, 0.01f, "Other items still refresh");
            Assert.AreEqual(realCdBefore, ikki.Inventory[realSlot].CooldownRemaining, 0.1f, "Zelretch Sword must never refresh another Zelretch Sword");
        }

        [Test]
        public void Consumables_MergePartialStacksOnSwapAndStashTransfer_PreservingCooldownAndFullStackSwap()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu);
            SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            // Adding PigBrick twice auto-stacks unbounded in one slot (6 + 6 = 12).
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrick));
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrick));
            Assert.AreEqual(ItemId.PigBrick, ikki.Inventory[0].Id);
            Assert.AreEqual(12, ikki.Inventory[0].Charges);
            Assert.IsTrue(ikki.Inventory[1].IsEmpty);

            // Separate stacks merge cleanly past 6: 4 + 5 -> 9, clearing source slot, keeping max cooldown and clearing refund grace.
            ikki.inventory[0] = new ItemSlot { Id = ItemId.PigBrick, Charges = 4, CooldownRemaining = 3f, RefundRemaining = 5f, RefundCharges = 4 };
            ikki.inventory[1] = new ItemSlot { Id = ItemId.PigBrick, Charges = 5, CooldownRemaining = 8f, RefundRemaining = 4f, RefundCharges = 5 };
            Assert.IsTrue(sim.SwapItemSlots(ikki, 1, 0));
            Assert.AreEqual(ItemId.PigBrick, ikki.Inventory[0].Id);
            Assert.AreEqual(9, ikki.Inventory[0].Charges);
            Assert.AreEqual(8f, ikki.Inventory[0].CooldownRemaining, 0.01f);
            Assert.AreEqual(0f, ikki.Inventory[0].RefundRemaining);
            Assert.IsTrue(ikki.Inventory[1].IsEmpty);

            // Point variant stacks with itself (6 + 6 -> 12), not with unit-target PigBrick.
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrickPoint)); // slot 1
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.PigBrickPoint)); // stacks into slot 1 -> 12
            Assert.AreEqual(12, ikki.Inventory[1].Charges);
            Assert.IsTrue(ikki.Inventory[2].IsEmpty);

            Assert.IsTrue(sim.SwapItemSlots(ikki, 0, 1));
            Assert.AreEqual(ItemId.PigBrickPoint, ikki.Inventory[0].Id);
            Assert.AreEqual(ItemId.PigBrick, ikki.Inventory[1].Id);

            // Stash transfer merges PigBrick stack into full main inventory even above 6 charges (9 + 6 -> 15).
            ikki.inventory[2] = new ItemSlot { Id = ItemId.GuardCharm };
            ikki.inventory[3] = new ItemSlot { Id = ItemId.GuardCharm };
            ikki.inventory[4] = new ItemSlot { Id = ItemId.GuardCharm };
            ikki.inventory[5] = new ItemSlot { Id = ItemId.GuardCharm };
            ikki.inventory[ItemCatalog.MainSlotCount] = new ItemSlot { Id = ItemId.PigBrick, Charges = 6 };
            Assert.IsTrue(sim.TransferStashToInventory(ikki));
            Assert.AreEqual(15, ikki.Inventory[1].Charges);
            Assert.IsTrue(ikki.Inventory[ItemCatalog.MainSlotCount].IsEmpty);
        }

        [Test]
        public void PigBrick_OutOfRange_ChasesIntoRange_AndFiresAutomatically()
        {
            var (ikki, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(900f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(ikki, ItemId.PigBrick);
            sim.ApplyModifier<InvisibleModifier>(ikki, ikki, 5f);

            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0, enemy.Position, enemy.Id)));
            Assert.IsTrue(ikki.HasPendingItem);
            Assert.IsNotNull(ikki.MoveTarget);
            Assert.AreEqual(6, ikki.Inventory[0].Charges);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.IsTrue(ikki.IsInvisible, "Chasing with PigBrick must not break invisibility before firing");

            // Round-trip mid-chase through snapshot.
            Run(0.3);
            Assert.IsTrue(ikki.HasPendingItem);
            Assert.AreEqual(0, sim.Projectiles.Count);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            Assert.IsTrue(mirror.GetUnit(ikki.Id).HasPendingItem);

            // Continue stepping until hero walks into PigBrick range and throws it.
            for (int i = 0; i < TestTime.Ticks(3f) && sim.Projectiles.Count == 0; i++) sim.Step();
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.IsFalse(ikki.HasPendingItem);
            Assert.IsFalse(ikki.IsInvisible);
            Assert.AreEqual(5, ikki.Inventory[0].Charges);
            Assert.LessOrEqual(Vector2.Distance(ikki.Position, enemy.Position), ItemCatalog.CastRange(ItemId.PigBrick) + 1f);
        }

        [Test]
        public void ReactionCharm_IgnoresBurnAndBleedDoT_StillTriggersOnNormalSkillHit()
        {
            var victim = sim.Spawn(0, Vector2.Zero, 3000f, 350f, Loadouts.Zenitsu);
            var lh = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 315f, Loadouts.LeiHeng);
            var vespa = sim.Spawn(1, new Vector2(-180f, 0f), 3000f, 330f, Loadouts.Vespa);
            Simulation.Face(lh, -Vector2.UnitX, instant: true);

            // Apply Lei Heng Burn (> 75 per 0.5 s tick) and Vespa Bleed (> 75 on skill cast).
            LeiHengD.Of(lh).ApplyBurn(sim, lh, victim, stacks: 20);
            BurnModifier.Of(victim).DpsPerStack = 12f; // 120 raw / 90 post-MR per 0.5 s tick
            VespaD.ApplyBleed(sim, vespa, victim, stacks: 10);
            VespaBleedModifier.Of(victim).AgiMultiplier = 0.2f; // 140 raw / 105 post-MR on skill cast (invariant to Vespa KV tuning)

            sim.TryAddItem(victim, ItemId.TohsakaTokiomi);
            Assert.IsTrue(sim.Apply(victim, Order.UseItem(0)));
            var charm = ReactionCharmModifier.Of(victim);
            Assert.IsNotNull(charm);

            // 1. Burn DoT tick (> 75 damage) must NOT pop ReactionCharm.
            float hpBeforeBurn = victim.Health;
            Run(0.55);
            Assert.Less(victim.Health, hpBeforeBurn - 75f, "Burn DoT tick must deal > 75 damage");
            Assert.IsFalse(charm.Triggered, "Burn DoT must not trigger ReactionCharm");
            Assert.IsFalse(lh.IsStunned);

            // 2. Vespa Bleed DoT on skill cast (> 75 damage) must NOT pop ReactionCharm.
            float hpBeforeBleed = victim.Health;
            Assert.IsTrue(sim.Apply(victim, Order.Cast(0, new Vector2(0f, 500f))));
            Assert.Less(victim.Health, hpBeforeBleed - 75f, "Vespa Bleed DoT must deal > 75 damage");
            Assert.IsFalse(charm.Triggered, "Vespa Bleed DoT must not trigger ReactionCharm");
            Run(0.06);
            Assert.IsFalse(lh.IsStunned || vespa.IsStunned);

            // 3. Normal > 75 skill hit (close-range Lei Heng Q) still pops the same ReactionCharm.
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, victim.Position)));
            Run(0.28);
            Assert.IsTrue(charm.Triggered, "Normal > 75 skill hit must still trigger ReactionCharm");
            Assert.IsTrue(lh.IsStunned, "Popped Tohsaka Tokiomi must stun the attacking hero");
        }

        [Test]
        public void ReactionCharm_AccumulatesSubThresholdDamage_AndRoundTripsSnapshot()
        {
            var (victim, _) = SpawnPair(0, Vector2.Zero, Loadouts.Ikki, Loadouts.Kiritsugu);
            var (enemy, _) = SpawnPair(1, new Vector2(180f, 0f), Loadouts.Zenitsu, Loadouts.Rin);
            sim.TryAddItem(victim, ItemId.TohsakaTokiomi);
            Assert.IsTrue(sim.Apply(victim, Order.UseItem(0)));
            var charm = ReactionCharmModifier.Of(victim);
            Assert.IsNotNull(charm);
            Assert.AreEqual(150f, charm.AccumulatedThreshold, 1e-4f);

            // Two sub-threshold hits (50 + 60 = 110 < 150) accumulate without triggering.
            sim.ApplyDamage(enemy, victim, 50f);
            sim.ApplyDamage(enemy, victim, 60f);
            Assert.IsFalse(charm.Triggered, "110 accumulated damage (< 150) must not trigger yet.");
            Assert.AreEqual(110f, charm.AccumulatedDamage, 1e-3f);

            // Snapshot round-trip preserves AccumulatedDamage and AccumulatedThreshold.
            byte[] snap;
            using (var ms = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(ms))
            {
                sim.WriteState(w);
                snap = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new System.IO.MemoryStream(snap))
            using (var r = new System.IO.BinaryReader(ms))
                mirror.ReadState(r);
            var mirroredCharm = ReactionCharmModifier.Of(mirror.GetUnit(victim.Id));
            Assert.IsNotNull(mirroredCharm);
            Assert.AreEqual(150f, mirroredCharm.AccumulatedThreshold, 1e-3f);
            Assert.AreEqual(110f, mirroredCharm.AccumulatedDamage, 1e-3f);

            // Third sub-threshold hit (+40 => 150 >= 150) triggers Tohsaka Tokiomi!
            sim.ApplyDamage(enemy, victim, 40f);
            Assert.IsTrue(charm.Triggered, "Accumulating >= 150 damage across sub-threshold hits must trigger ReactionCharm.");
            Run(0.06);
            Assert.IsTrue(enemy.IsStunned, "Triggered Tohsaka Tokiomi must stun the attacking enemy.");
        }

        [Test]
        public void TeterivBeer_StacksUnbounded_Heals400Over5s_BreaksOnDamage_Cooldown20s_AndRoundTrips()
        {
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Kiritsugu, maxHp: 2000f);
            var (enemy, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin, maxHp: 2000f);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.AreEqual(500, ItemCatalog.Cost(ItemId.TeterivBeer));
            ikki.Gold = 500 * 120;
            for (int i = 0; i < 120; i++) Assert.IsTrue(sim.BuyShopItem(ikki, ItemId.TeterivBeer));
            Assert.AreEqual(0, ikki.Gold);
            Assert.AreEqual(ItemId.TeterivBeer, ikki.Inventory[0].Id);
            Assert.AreEqual(120, ikki.Inventory[0].Charges, "Teteriv Beer stacks past 99 in one slot");
            Assert.IsTrue(ikki.Inventory[1].IsEmpty);

            // Drop HP to 1000, drink while moving -> immediate (keeps move target), consumes 1 charge, 20s CD, heals exact 400 HP in 5s.
            sim.ApplyDamage(enemy, ikki, 1000f);
            Assert.AreEqual(1000f, ikki.Health, 0.01f);
            Assert.IsTrue(sim.Apply(ikki, Order.Move(s0 + new Vector2(300f, 0f))));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.AreEqual(119, ikki.Inventory[0].Charges);
            Assert.AreEqual(20f, ikki.Inventory[0].CooldownRemaining, 0.05f);
            Assert.IsNotNull(ikki.MoveTarget, "Immediate consumable must not cancel move order");
            Assert.IsNotNull(TeterivBeerModifier.Of(ikki));

            // Snapshot mid-heal preserves >99 stack count and active modifier bit-for-bit.
            Run(2.5);
            Assert.AreEqual(1200f, ikki.Health, 2f);
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(119, mirror.GetUnit(ikki.Id).Inventory[0].Charges);
            Assert.IsNotNull(TeterivBeerModifier.Of(mirror.GetUnit(ikki.Id)));

            Run(2.6);
            Assert.IsNull(TeterivBeerModifier.Of(ikki));
            Assert.AreEqual(1400f, ikki.Health, 0.1f, "Full 5s duration restores exactly 400 HP");

            // Wait out 20s CD, activate again, verify invulnerable 0-damage hit keeps buff, real damage breaks it immediately.
            Run(15.5);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.AreEqual(118, ikki.Inventory[0].Charges);
            Run(1.0);
            Assert.AreEqual(1480f, ikki.Health, 2f);
            sim.ApplyModifier<ProtectionModifier>(ikki, ikki, 0.2f);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ikki, 100f));
            Assert.IsNotNull(TeterivBeerModifier.Of(ikki), "0-damage invulnerable hit must not cancel heal");
            Run(0.25);

            sim.ApplyDamage(enemy, ikki, 50f);
            Assert.IsNull(TeterivBeerModifier.Of(ikki), "Taking damage cancels Teteriv Beer heal immediately");
            float hpAfterBreak = ikki.Health;
            Run(3.0);
            Assert.AreEqual(hpAfterBreak, ikki.Health, 0.01f);

            // Using last charge clears the slot cleanly.
            ikki.inventory[0].Charges = 1;
            ikki.inventory[0].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.IsTrue(ikki.Inventory[0].IsEmpty);
        }

        [Test]
        public void PigBrick_TargetedAppliesBasicBuffDispel_PointDoesNot()
        {
            var s0 = new Vector2(-200f, 0f);
            var s1 = new Vector2(200f, 0f);
            var (ikki, _) = SpawnPair(0, s0, Loadouts.Ikki, Loadouts.Rin);
            var (zen, _) = SpawnPair(1, s1, Loadouts.Zenitsu, Loadouts.Rin);
            sim.StartMatch(s0, s1, Vector2.Zero);

            sim.TryAddItem(ikki, ItemId.PigBrickPoint);
            int pointSlot = ikki.FindItemSlot(ItemId.PigBrickPoint);
            sim.ApplyModifier<TohsakaGuardBuffModifier>(zen, zen, 10f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(pointSlot, s1)));
            Run(0.7);
            Assert.IsTrue(zen.IsStunned, "Linear PigBrickPoint must hit target");
            Assert.IsNotNull(TohsakaGuardBuffModifier.Of(zen), "Linear PigBrickPoint must not dispel buffs");

            Run(15.5);
            sim.TryAddItem(ikki, ItemId.PigBrick);
            int targetSlot = ikki.FindItemSlot(ItemId.PigBrick);
            sim.TryAddItem(zen, ItemId.DanteClock);
            int clockSlot = zen.FindItemSlot(ItemId.DanteClock);
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(clockSlot)));
            sim.ApplyModifier<TohsakaGuardBuffModifier>(zen, zen, 10f);
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(targetSlot, zen.Position, zen.Id)));
            Run(0.7);
            Assert.IsTrue(zen.IsStunned, "Targeted PigBrick must hit target");
            Assert.IsNull(TohsakaGuardBuffModifier.Of(zen), "Targeted PigBrick must apply basic buff dispel");
            Assert.IsNull(DanteClockModifier.Of(zen), "Targeted PigBrick basic dispel must remove DanteClockModifier");
            Assert.IsFalse(zen.RoundRevivePending, "Dispelled DanteClock must clear RoundRevivePending");
        }
    }
}
