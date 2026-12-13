using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class KaleidoscopeTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        [Test]
        public void Kaleidoscope_CatalogAndShopPlacement_MatchSpec()
        {
            Assert.AreEqual(5000, ItemCatalog.Cost(ItemId.Kaleidoscope));
            Assert.AreEqual(70f, ItemCatalog.KaleidoscopeCooldown, 0.001f);
            Assert.AreEqual(3f, ItemCatalog.KaleidoscopeDuration, 0.001f);
            Assert.AreEqual(15f, ItemCatalog.KaleidoscopeDamageAmpPercent, 0.001f);
            Assert.IsTrue(ItemCatalog.IsBaseShopItem(ItemId.Kaleidoscope));
            Assert.IsFalse(ItemCatalog.IsBuyableAnywhere(ItemId.Kaleidoscope));
            Assert.IsFalse(ItemCatalog.IsBlackMarketExclusive(ItemId.Kaleidoscope));
            Assert.IsTrue(ItemCatalog.IsActive(ItemId.Kaleidoscope));
            Assert.IsTrue(ItemCatalog.IsImmediate(ItemId.Kaleidoscope));
            Assert.AreEqual(ItemTargetKind.NoTarget, ItemCatalog.TargetKindOf(ItemId.Kaleidoscope));
            Assert.AreEqual(0, ItemCatalog.InitialCharges(ItemId.Kaleidoscope));
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.Kaleidoscope));

            bool inBlue = false;
            for (int t = 0; t < BlackMarketState.TierDefinitions.Count; t++)
            {
                var info = BlackMarketState.TierDefinitions[t];
                if (info.Tier != BlackMarketTier.Blue) continue;
                for (int i = 0; i < info.Items.Count; i++)
                    if (info.Items[i] == ItemId.Kaleidoscope) inBlue = true;
            }
            Assert.IsTrue(inBlue, "Kaleidoscope must belong to BlackMarketTier.Blue.");
        }

        [Test]
        public void Kaleidoscope_AmplifiesDamage_SurvivesDispel_ReturnsAndRemovesStunAfter3Seconds()
        {
            var sim = new Simulation();
            var startPos = new Vector2(120f, -240f);
            var hero = sim.Spawn(0, startPos, 2000f, 400f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 400f, Loadouts.Zenitsu);

            Assert.IsTrue(sim.TryAddItem(hero, ItemId.Kaleidoscope));
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0)));
            Assert.AreEqual(70f, hero.Inventory[0].CooldownRemaining, 0.05f);

            var mod = KaleidoscopeModifier.Of(hero);
            Assert.IsNotNull(mod);
            Assert.AreEqual(startPos.X, mod.MarkedPosition.X, 0.01f);
            Assert.AreEqual(startPos.Y, mod.MarkedPosition.Y, 0.01f);
            Assert.AreEqual(1.15f, hero.IncomingDamageMultiplier, 0.001f);

            // Moves far away during the 3 s window and takes +15% amplified damage.
            var movedPos = new Vector2(900f, 350f);
            hero.Position = movedPos;
            float hpBefore = hero.Health;
            sim.ApplyDamage(enemy, hero, 200f);
            Assert.AreEqual(hpBefore - 230f, hero.Health, 0.5f, "Kaleidoscope must increase incoming damage by +15%.");

            // Cannot be dispelled (strong or basic, buff or debuff).
            sim.Dispel(hero, strong: true, buffs: true, debuffs: true);
            Assert.IsNotNull(KaleidoscopeModifier.Of(hero), "Kaleidoscope must not be dispellable.");

            // Apply stun & knockback right before return; Kaleidoscope must cleanse stun and return to startPos.
            StepSeconds(sim, 2.5f);
            sim.ApplyModifier<StunModifier>(hero, enemy, 4f);
            sim.ApplyKnockback(hero, enemy, Vector2.UnitX, 300f, 0.6f);
            Assert.IsTrue(hero.IsStunned);

            StepSeconds(sim, 0.6f);
            Assert.IsNull(KaleidoscopeModifier.Of(hero));
            Assert.IsFalse(hero.IsStunned, "Kaleidoscope return must remove stun.");
            Assert.IsNull(hero.Knockback, "Kaleidoscope return must clear active knockback.");
            Assert.AreEqual(1f, hero.IncomingDamageMultiplier, 0.001f);
            Assert.Less(Vector2.Distance(startPos, hero.Position), 5f, "Hero must return to the marked position.");

            bool sawDepart = false, sawArrive = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Kind != SimEventKind.ItemEffect || ev.UnitId != hero.Id || (ItemId)ev.AbilityIndex != ItemId.Kaleidoscope)
                    continue;
                if (ev.SecondaryId == 0) sawDepart = true;
                if (ev.SecondaryId == 1) sawArrive = true;
            }
            Assert.IsTrue(sawDepart && sawArrive, "Kaleidoscope must emit departure (0) and arrival (1) ItemEffect events.");
        }

        [Test]
        public void Kaleidoscope_DeathBeforeExpiry_CancelsReturnAndDoesNotRevive()
        {
            var sim = new Simulation();
            var startPos = new Vector2(100f, 100f);
            var hero = sim.Spawn(0, startPos, 500f, 400f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(300f, 100f), 2000f, 400f, Loadouts.Zenitsu);

            Assert.IsTrue(sim.TryAddItem(hero, ItemId.Kaleidoscope));
            Assert.IsTrue(sim.Apply(hero, Order.UseItem(0)));

            var deathPos = new Vector2(600f, 100f);
            hero.Position = deathPos;
            sim.ApplyDamage(enemy, hero, 1000f);
            Assert.IsFalse(hero.IsAlive);
            Assert.IsNull(KaleidoscopeModifier.Of(hero));

            StepSeconds(sim, 3.2f);
            Assert.IsFalse(hero.IsAlive, "Kaleidoscope must never revive a dead hero.");
            Assert.Less(Vector2.Distance(deathPos, hero.Position), 5f, "Dead hero must remain at death position.");
        }

        [Test]
        public void Kaleidoscope_SnapshotRoundTrip_PreservesMarkAndAmp()
        {
            var server = new Simulation();
            var markPos = new Vector2(-325.5f, 412.25f);
            var hero = server.Spawn(0, markPos, 2000f, 400f, Loadouts.Ikki);
            Assert.IsTrue(server.TryAddItem(hero, ItemId.Kaleidoscope));
            Assert.IsTrue(server.Apply(hero, Order.UseItem(0)));
            hero.Position = new Vector2(400f, -100f);
            StepSeconds(server, 1.0f);

            byte[] snapshot;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                server.WriteState(bw);
                snapshot = ms.ToArray();
            }

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(snapshot))
            using (var br = new BinaryReader(ms))
            {
                mirror.ReadState(br);
            }

            var mirroredHero = mirror.GetUnit(hero.Id);
            var mirroredMod = KaleidoscopeModifier.Of(mirroredHero);
            Assert.IsNotNull(mirroredMod);
            Assert.AreEqual(markPos.X, mirroredMod.MarkedPosition.X, 0.01f);
            Assert.AreEqual(markPos.Y, mirroredMod.MarkedPosition.Y, 0.01f);
            Assert.AreEqual(15f, mirroredMod.DamageAmpPercent, 0.01f);
            Assert.AreEqual(3f, mirroredMod.TotalDuration, 0.01f);
            Assert.AreEqual(2f, mirroredMod.Remaining, 0.1f);
        }
    }
}
