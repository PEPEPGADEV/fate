using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class CraftBeerTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [Test]
        public void CraftBeer_IsBlueBlackMarket2000g30sConsumable_AndRefillsUniqueHeroResources()
        {
            Assert.AreEqual(2000, ItemCatalog.Cost(ItemId.CraftBeer));
            Assert.AreEqual(30f, ItemCatalog.CraftBeerCooldown, 0.001f);
            Assert.IsTrue(ItemCatalog.IsBlackMarketExclusive(ItemId.CraftBeer));
            Assert.IsFalse(ItemCatalog.IsBaseShopItem(ItemId.CraftBeer));
            Assert.IsTrue(ItemCatalog.IsProjectionForbidden(ItemId.CraftBeer));
            Assert.IsTrue(ItemCatalog.IsActive(ItemId.CraftBeer));
            Assert.IsTrue(ItemCatalog.IsImmediate(ItemId.CraftBeer));
            Assert.AreEqual(1, ItemCatalog.InitialCharges(ItemId.CraftBeer));
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.CraftBeer));

            bool inBlue = false;
            bool inPurple = false;
            int expectedStartPrice = 0;
            for (int t = 0; t < BlackMarketState.TierDefinitions.Count; t++)
            {
                var info = BlackMarketState.TierDefinitions[t];
                for (int i = 0; i < info.Items.Count; i++)
                {
                    if (info.Items[i] != ItemId.CraftBeer) continue;
                    if (info.Tier == BlackMarketTier.Blue)
                    {
                        inBlue = true;
                        expectedStartPrice = (int)(ItemCatalog.Cost(ItemId.CraftBeer) * info.PriceScale);
                    }
                    if (info.Tier == BlackMarketTier.Purple) inPurple = true;
                }
            }
            Assert.IsTrue(inBlue, "CraftBeer must belong to BlackMarketTier.Blue.");
            Assert.IsFalse(inPurple, "CraftBeer must not remain in BlackMarketTier.Purple.");
            Assert.AreEqual(1500, expectedStartPrice, "Blue-tier CraftBeer auction start price must be 0.75 * 2000 = 1500.");

            // Forbidden from Emiya Shirou's Projection.
            var projSim = new Simulation();
            var projHero = projSim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var shiro = projSim.SpawnMaster(projHero, Loadouts.Shiro);
            shiro.MasterUpgraded = true;
            shiro.MasterMaxMana = 5;
            shiro.MasterMana = 5;
            ShiroEvolution.Sync(projSim, shiro);
            var proj = ShiroProjection.Of(shiro);
            int rSlot = -1;
            for (int i = 0; i < shiro.Abilities.Count; i++)
                if (shiro.Abilities[i] is MasterProvisionPassive) { rSlot = i; break; }
            Assert.GreaterOrEqual(rSlot, 0);
            Assert.IsFalse(proj.IsProjectableItem(projHero, ItemId.CraftBeer), "CraftBeer must not be projectable via Master Shirou.");
            Assert.IsFalse(proj.CanStartProjection(projSim, shiro, ItemId.CraftBeer, out string reason));
            Assert.AreEqual("НЕДОСТУПНО", reason);
            Assert.IsFalse(projSim.Apply(projHero, Order.CastLine(rSlot, default, (int)ItemId.CraftBeer).WithMaster(true)),
                "Casting Shirou Projection on CraftBeer must be rejected.");

            // 1. Zenitsu: fills StoredCharge to EffectiveMaxCharge (10 base), disappears on use, and keeps 30 s shared CD on a second bottle.
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.TryAddItem(zen, ItemId.CraftBeer));
            Assert.IsTrue(sim.Apply(zen, Order.UseItem(0)));
            Assert.AreEqual(10f, ZenitsuD.Of(zen).StoredCharge, 0.001f);
            Assert.IsTrue(zen.Inventory[0].IsEmpty, "CraftBeer must be consumed on use.");
            Assert.IsTrue(sim.TryAddItem(zen, ItemId.CraftBeer));
            Assert.AreEqual(30f, zen.Inventory[0].CooldownRemaining, 0.05f, "Hero 30 s cooldown must persist across another CraftBeer.");
            Assert.IsFalse(sim.Apply(zen, Order.UseItem(0)), "Second CraftBeer must not be usable while 30 s cooldown is active.");

            // 2. Vespa: immediately fills Shin to 1000/1000 and enters ShinActive.
            var vespa = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 350f, Loadouts.Vespa);
            Assert.IsTrue(sim.TryAddItem(vespa, ItemId.CraftBeer));
            Assert.IsTrue(sim.Apply(vespa, Order.UseItem(0)));
            var vd = VespaD.Of(vespa);
            Assert.AreEqual(VespaShinPhase.ShinActive, vd.ShinPhase);
            Assert.AreEqual(vd.ShinMax, vd.ShinCharge, 0.01f);
            Assert.GreaterOrEqual(vd.MangStacks, 1);

            // 3. Li Shuwen: fills active Harmony & Destruction to 100.
            var li = sim.Spawn(0, new Vector2(400f, 0f), 2000f, 350f, Loadouts.LiShuwen);
            Assert.IsTrue(sim.TryAddItem(li, ItemId.CraftBeer));
            Assert.IsTrue(sim.Apply(li, Order.UseItem(0)));
            var lid = LiShuwenD.Of(li);
            Assert.AreEqual(lid.HarmonyMax, lid.Harmony, 0.01f);
            Assert.AreEqual(lid.DestructionMax, lid.Destruction, 0.01f);

            // 4. Lei Heng: refills full cylinder with plain Tigermark rounds (never Savage, even with Red 2 TiantuiStar) without spending Red 1 reload.
            var lei = sim.Spawn(0, new Vector2(600f, 0f), 2000f, 350f, Loadouts.LeiHeng);
            lei.TalentMask |= (ushort)(1 << LeiHengTalents.TiantuiStar);
            var lhd = LeiHengD.Of(lei);
            lhd.Ammo = 0;
            lhd.LoadedKind = LeiHengAmmoKind.None;
            Assert.IsTrue(sim.TryAddItem(lei, ItemId.CraftBeer));
            Assert.IsTrue(sim.Apply(lei, Order.UseItem(0)));
            Assert.AreEqual(lhd.EffectiveMaxAmmo(lei), lhd.Ammo);
            Assert.AreEqual(LeiHengAmmoKind.Tigermark, lhd.LoadedKind, "CraftBeer must load regular Tigermark rounds, not Savage.");
            Assert.IsFalse(lhd.ReloadUsedThisRound);

            // 5. Metal Bat: fills Fighting Spirit to MaxSpirit (100 base).
            var bat = sim.Spawn(0, new Vector2(800f, 0f), 2000f, 350f, Loadouts.MetalBat);
            Assert.IsTrue(sim.TryAddItem(bat, ItemId.CraftBeer));
            Assert.IsTrue(sim.Apply(bat, Order.UseItem(0)));
            var mbd = MetalBatD.Of(bat);
            Assert.AreEqual(mbd.MaxSpirit(bat), mbd.Spirit, 0.01f);

            // 6. Billy: refills revolver cylinder to MaxBullets (6) and advances ReloadSeq for drum animation.
            var billy = sim.Spawn(0, new Vector2(900f, 0f), 1900f, 330f, Loadouts.Billy);
            var bd = BillyD.Of(billy);
            Assert.IsTrue(bd.TrySpend(sim, billy, 5, requireArmed: false));
            Assert.AreEqual(1, bd.Bullets);
            int reloadSeqBefore = bd.ReloadSeq;
            Assert.IsTrue(sim.TryAddItem(billy, ItemId.CraftBeer));
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(0)));
            Assert.AreEqual(bd.MaxBullets, bd.Bullets);
            Assert.AreEqual(reloadSeqBefore + 1, bd.ReloadSeq);
            Assert.IsTrue(billy.Inventory[0].IsEmpty);

            // 7. Ikki: no unique resource — safe no-op that consumes the item and still starts 30 s cooldown.
            var ikki = sim.Spawn(0, new Vector2(1000f, 0f), 2000f, 350f, Loadouts.Ikki);
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.CraftBeer));
            Assert.IsTrue(sim.Apply(ikki, Order.UseItem(0)));
            Assert.IsTrue(ikki.Inventory[0].IsEmpty);
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.CraftBeer));
            Assert.AreEqual(30f, ikki.Inventory[0].CooldownRemaining, 0.05f);
        }
    }
}
