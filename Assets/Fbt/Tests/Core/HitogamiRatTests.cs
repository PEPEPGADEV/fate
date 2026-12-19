using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class HitogamiRatTests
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

        Unit FindLiveRat()
        {
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Loadout == Loadouts.HitogamiRat && sim.Units[i].IsAlive)
                    return sim.Units[i];
            return null;
        }

        [Test]
        public void HitogamiRat_ChasesRidesHeadInflatesExplodesApplies10sPoison_AndRoundTrips()
        {
            Assert.AreEqual(6000, ItemCatalog.Cost(ItemId.HitogamiRat));
            Assert.IsFalse(ItemCatalog.IsBaseShopItem(ItemId.HitogamiRat));
            Assert.IsTrue(ItemCatalog.IsBlackMarketExclusive(ItemId.HitogamiRat));
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.HitogamiRat));
            Assert.IsTrue(BlackMarketState.TryGetDuelDirectTier(ItemId.HitogamiRat, out var bmTier));
            Assert.AreEqual(BlackMarketTier.Purple, bmTier.Tier);
            Assert.AreEqual(6000, BlackMarketState.DuelDirectPrice(ItemId.HitogamiRat));
            Assert.AreEqual(450f, ItemCatalog.HitogamiRatExplosionRadius, 0.01f);
            Assert.AreEqual(ItemTargetKind.UnitEnemy, ItemCatalog.TargetKindOf(ItemId.HitogamiRat));

            var caster = sim.Spawn(0, Vector2.Zero, 2000f, 320f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            var bystander = sim.Spawn(1, new Vector2(920f, 0f), 2000f, 320f, Loadouts.Vespa);
            var farEnemy = sim.Spawn(1, new Vector2(1200f, 0f), 2000f, 320f, Loadouts.Vespa);

            Assert.IsTrue(sim.TryAddItem(caster, ItemId.HitogamiRat));
            // Face enemy before casting to avoid turn delay.
            Simulation.Face(caster, new Vector2(1f, 0f), instant: true);
            Assert.IsTrue(sim.UseItem(caster, 0, enemy.Position, enemy.Id));
            Assert.IsTrue(caster.Inventory[0].IsEmpty, "Single-charge Hitogami Rat must be consumed on cast.");

            var rat = FindLiveRat();
            Assert.IsNotNull(rat, "Casting Hitogami Rat must spawn the rat summon.");
            var ratAb = HitogamiRatAbility.Of(rat);
            Assert.IsNotNull(ratAb);
            Assert.AreEqual(HitogamiRatStage.Chasing, ratAb.Stage);
            Assert.AreEqual(0f, sim.GetUnitVision(rat).Radius, "Rat summon must not grant vision.");

            // Let rat run up to enemy, leap, and start inflating on head.
            Run(1.2);
            Assert.AreEqual(HitogamiRatStage.Inflating, ratAb.Stage, "Rat must reach enemy and start inflating.");
            Assert.IsFalse(enemy.IsStunned, "Sitting on enemy head must not stun.");

            // Move enemy while rat is inflating: rat must ride on enemy's exact position.
            sim.IssueMove(enemy, new Vector2(520f, 0f));
            Run(0.5);
            Assert.AreEqual(HitogamiRatStage.Inflating, ratAb.Stage);
            Assert.Less(Vector2.Distance(rat.Position, enemy.Position), 1f, "Inflating rat must stay locked to enemy position.");

            // Snapshot round-trip mid-inflation must match byte-for-byte.
            var midBytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, midBytes);
            CollectionAssert.AreEqual(midBytes, Snapshot(mirror));

            // Step until detonation (~3.37 s inflate) -> explosion + 10 s poison.
            float hpBeforeBlast = enemy.Health;
            int safetyTicks = TestTime.Ticks(4.0);
            while (rat.IsAlive && safetyTicks-- > 0) sim.Step();
            Assert.IsFalse(rat.IsAlive, "Rat must despawn after detonation.");

            float expectedBlastEnemy = hpBeforeBlast - ItemCatalog.HitogamiRatExplosionDamage * (1f - enemy.MagicResistance);
            Assert.AreEqual(expectedBlastEnemy, enemy.Health, 0.5f, "Primary enemy must take explosion damage.");
            Assert.Less(bystander.Health, 2000f, "Nearby enemy within 450 u AoE must also take blast damage.");
            Assert.AreEqual(2000f, farEnemy.Health, 0.01f, "Far enemy outside 450 u must be untouched.");

            var poison = HitogamiPoisonModifier.Of(enemy);
            Assert.IsNotNull(poison, "Explosion must apply 10-second poison debuff.");
            Assert.AreEqual(10f, poison.Remaining, 0.05f);
            Assert.IsNotNull(HitogamiPoisonModifier.Of(bystander), "Bystander in AoE must also be poisoned.");
            Assert.IsNull(HitogamiPoisonModifier.Of(farEnemy));

            // Snapshot round-trip while poisoned must match byte-for-byte.
            var poisonBytes = Snapshot(sim);
            Restore(mirror, poisonBytes);
            CollectionAssert.AreEqual(poisonBytes, Snapshot(mirror));

            // Run full 10 seconds of poison ticks and confirm poison deals full DoT and expires cleanly.
            float hpRightAfterBlast = enemy.Health;
            Run(10.2);
            Assert.IsNull(HitogamiPoisonModifier.Of(enemy), "Poison must expire after 10 s.");
            float expectedTotalPoison = ItemCatalog.HitogamiRatPoisonDps * ItemCatalog.HitogamiRatPoisonDuration * (1f - enemy.MagicResistance);
            float actualPoisonDealt = hpRightAfterBlast - enemy.Health;
            Assert.AreEqual(expectedTotalPoison, actualPoisonDealt, 45f, "10 s poison ticks must deal expected magical damage.");
        }

        [Test]
        public void HitogamiRat_RespectsLevel2ShieldPiercesLevel1AndBasicDispel()
        {
            Assert.AreEqual(2, ItemCatalog.CombatLevelOf(ItemId.HitogamiRat));

            var caster = sim.Spawn(0, Vector2.Zero, 2000f, 320f, Loadouts.Ikki);
            var enemyLvl2 = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            var enemyLvl1 = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 320f, Loadouts.Vespa);

            Assert.IsTrue(sim.TryAddItem(caster, ItemId.HitogamiRat));
            Assert.IsTrue(sim.TryAddItem(enemyLvl1, ItemId.GuardCharm));
            Simulation.Face(caster, new Vector2(1f, 0f), instant: true);
            Assert.IsTrue(sim.UseItem(caster, 0, enemyLvl2.Position, enemyLvl2.Id));

            // Wait until rat is inflating, then apply LVL 2 defense on enemyLvl2 and LVL 1 GuardCharm on enemyLvl1.
            Run(3.2);
            var rat = FindLiveRat();
            Assert.IsNotNull(rat);
            Assert.AreEqual(HitogamiRatStage.Inflating, HitogamiRatAbility.Of(rat).Stage);

            sim.ApplyDefense(enemyLvl2, enemyLvl2, 2, 2f, 360f, ParryKind.None);
            Assert.IsTrue(sim.UseItem(enemyLvl1, 0));
            Run(1.0);
            Assert.IsFalse(rat.IsAlive, "Rat must have detonated.");
            Assert.AreEqual(2000f, enemyLvl2.Health, 0.01f, "LVL 2 shield must block LVL 2 rat explosion damage.");
            Assert.IsNull(HitogamiPoisonModifier.Of(enemyLvl2), "Blocked rat explosion must not apply poison.");
            Assert.Less(enemyLvl1.Health, 2000f, "LVL 2 rat explosion must pierce LVL 1 Guard Charm.");
            Assert.IsNotNull(HitogamiPoisonModifier.Of(enemyLvl1), "Pierced target must receive 10 s poison.");

            // Direct poison application must be cleanly removable by basic dispel.
            sim.Dispel(enemyLvl1, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(HitogamiPoisonModifier.Of(enemyLvl1), "Hitogami poison must be basic-dispellable.");
        }
    }
}
