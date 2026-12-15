using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class DoomShroomTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--) sim.Step();
        }

        static byte[] Snapshot(Simulation world)
        {
            using var ms = new MemoryStream();
            world.WriteState(new BinaryWriter(ms));
            return ms.ToArray();
        }

        static void Restore(Simulation world, byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            world.ReadState(new BinaryReader(ms));
        }

        [Test]
        public void DoomShroom_TriggersOnDeathFromMainInventory_ExplodesInnerAndOuterAfter3s_AndRoundTrips()
        {
            Assert.AreEqual(7500, ItemCatalog.Cost(ItemId.DoomShroom));
            Assert.IsTrue(ItemCatalog.IsBaseShopItem(ItemId.DoomShroom));
            Assert.IsFalse(ItemCatalog.IsActive(ItemId.DoomShroom));
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.DoomShroom));

            var owner = sim.Spawn(0, Vector2.Zero, 2000f, 320f, Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Vespa);
            var enemyInner = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            var enemyOuter = sim.Spawn(1, new Vector2(850f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            var enemyFar = sim.Spawn(1, new Vector2(1300f, 0f), 2000f, 320f, Loadouts.Zenitsu);

            Assert.IsTrue(sim.TryAddItem(owner, ItemId.DoomShroom));
            Assert.IsTrue(sim.TryAddItem(owner, ItemId.DoomShroom)); // Duplicate must share 60s CD, never double-spawn.

            // Killing owner consumes the triggered Doom Shroom slot, spawns 1 stationary bomb, and puts any duplicate slot on 60 s shared CD.
            sim.ApplyDamage(enemyInner, owner, 5000f);
            Assert.IsFalse(owner.IsAlive);
            Assert.AreEqual(1, sim.Projectiles.Count, "Doom Shroom must spawn exactly one bomb on death.");
            Assert.AreEqual(ItemId.DoomShroom, sim.Projectiles[0].SourceItem);
            Assert.AreEqual(0f, sim.Projectiles[0].Speed);
            Assert.IsTrue(owner.Inventory[0].IsEmpty, "Triggered Doom Shroom must be consumed and disappear from inventory.");
            Assert.AreEqual(ItemId.DoomShroom, owner.Inventory[1].Id, "Second Doom Shroom stays in inventory.");
            Assert.Greater(owner.Inventory[1].CooldownRemaining, 59f);

            // Snapshot round-trip mid-fuse preserves stationary Doom Shroom projectile and cooldown cleanly.
            Run(1.5);
            Assert.AreEqual(1, sim.Projectiles.Count);
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(1, mirror.Projectiles.Count);
            Assert.AreEqual(ItemId.DoomShroom, mirror.Projectiles[0].SourceItem);

            // Detonates at 3.0 s: inner (<=500) takes 1600 mag + 2s stun (allies included!), outer (500..1100) takes 500 mag + 1s stun; far untouched.
            Assert.AreEqual(1600f, ItemCatalog.DoomShroomInnerDamage, 0.01f);
            Assert.AreEqual(500f, ItemCatalog.DoomShroomOuterDamage, 0.01f);
            Run(1.6);
            Assert.AreEqual(0, sim.Projectiles.Count);
            float expectedAllyInner = 2000f - ItemCatalog.DoomShroomInnerDamage * (1f - ally.MagicResistance);
            Assert.AreEqual(expectedAllyInner, ally.Health, 0.5f, "Doom Shroom must damage allies too.");
            Assert.IsTrue(ally.IsStunned, "Doom Shroom must stun allies too.");
            Assert.AreEqual(2000f, enemyFar.Health, 0.01f, "Enemies outside 1100 u must not be hit.");
            Assert.IsFalse(enemyFar.IsStunned);

            float expectedInner = 2000f - ItemCatalog.DoomShroomInnerDamage * (1f - enemyInner.MagicResistance);
            float expectedOuter = 2000f - ItemCatalog.DoomShroomOuterDamage * (1f - enemyOuter.MagicResistance);
            Assert.AreEqual(expectedInner, enemyInner.Health, 0.5f, "Inner enemy takes 1600 magical damage.");
            Assert.AreEqual(expectedOuter, enemyOuter.Health, 0.5f, "Outer enemy takes 500 magical damage.");
            Assert.IsTrue(enemyInner.IsStunned);
            Assert.IsTrue(enemyOuter.IsStunned);

            // Outer 1.0 s stun expires before inner 2.0 s stun.
            Run(1.1);
            Assert.IsFalse(enemyOuter.IsStunned, "Outer 1.0 s stun expires.");
            Assert.IsTrue(enemyInner.IsStunned, "Inner 2.0 s stun is still active.");
            Run(1.1);
            Assert.IsFalse(enemyInner.IsStunned, "Inner 2.0 s stun expires.");
        }

        [Test]
        public void DoomShroom_DoesNotTriggerFromStash_OrWhileOnCooldown()
        {
            var owner = sim.Spawn(0, Vector2.Zero, 2000f, 320f, Loadouts.Ikki);
            var killer = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Zenitsu);

            // Stash-only Doom Shroom must NOT trigger on death.
            Assert.IsTrue(sim.TryAddItem(owner, ItemId.DoomShroom, preferMain: false));
            Assert.AreEqual(ItemId.DoomShroom, owner.Inventory[ItemCatalog.MainSlotCount].Id);
            sim.ApplyDamage(killer, owner, 5000f);
            Assert.IsFalse(owner.IsAlive);
            Assert.AreEqual(0, sim.Projectiles.Count, "Stash Doom Shroom must not trigger on death.");
        }
    }
}
