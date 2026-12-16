using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class SquashTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static Unit FindSquash(Simulation sim)
        {
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Loadout == Loadouts.Squash && sim.Units[i].IsAlive)
                    return sim.Units[i];
            return null;
        }

        [Test]
        public void Squash_CatalogAndShopPlacement_MatchPvzTimings()
        {
            Assert.AreEqual(5000, ItemCatalog.Cost(ItemId.Squash));
            Assert.AreEqual(20f, ItemCatalog.SquashCooldown, 0.001f);
            Assert.AreEqual(0, ItemCatalog.CombatLevelOf(ItemId.Squash));
            Assert.AreEqual(450f, ItemCatalog.CastRange(ItemId.Squash), 0.001f);
            Assert.AreEqual(320f, ItemCatalog.SquashDetectionRadius, 0.001f);
            Assert.AreEqual(420f, ItemCatalog.SquashMaxJumpRange, 0.001f);
            Assert.AreEqual(125f, ItemCatalog.SquashDirectRadius, 0.001f);
            Assert.AreEqual(240f, ItemCatalog.SquashImpactRadius, 0.001f);
            Assert.AreEqual(1000f, ItemCatalog.SquashDirectDamage, 0.001f);
            Assert.AreEqual(400f, ItemCatalog.SquashDamage, 0.001f);
            Assert.AreEqual(1.8f, ItemCatalog.SquashDirectStunDuration, 0.001f);
            Assert.AreEqual(0.8f, ItemCatalog.SquashStunDuration, 0.001f);
            Assert.AreEqual(0.80f, ItemCatalog.SquashLookDuration, 0.001f);
            Assert.AreEqual(0.45f, ItemCatalog.SquashPreLaunchDuration, 0.001f);
            Assert.AreEqual(0.50f, ItemCatalog.SquashRiseDuration, 0.001f);
            Assert.AreEqual(0.28f, ItemCatalog.SquashFallDuration, 0.001f);
            Assert.AreEqual(0.38f, ItemCatalog.SquashSlamHoldDuration, 0.001f);
            Assert.IsFalse(ItemCatalog.IsBaseShopItem(ItemId.Squash));
            Assert.IsTrue(ItemCatalog.IsBlackMarketExclusive(ItemId.Squash));
            Assert.IsFalse(ItemCatalog.IsBuyableAnywhere(ItemId.Squash));
            Assert.IsTrue(ItemCatalog.IsStackable(ItemId.Squash));
            Assert.AreEqual(1, ItemCatalog.InitialCharges(ItemId.Squash));
            Assert.AreEqual(ItemTargetKind.Point, ItemCatalog.TargetKindOf(ItemId.Squash));
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.Squash));

            bool inPurple = false;
            for (int t = 0; t < BlackMarketState.TierDefinitions.Count; t++)
            {
                var info = BlackMarketState.TierDefinitions[t];
                if (info.Tier != BlackMarketTier.Purple) continue;
                for (int i = 0; i < info.Items.Count; i++)
                    if (info.Items[i] == ItemId.Squash) inPurple = true;
            }
            Assert.IsTrue(inPurple, "Squash must belong to BlackMarketTier.Purple.");

            var shopSim = new Simulation();
            var s0 = new Vector2(-2000f, 0f);
            var s1 = new Vector2(2000f, 0f);
            var buyer = shopSim.Spawn(0, s0, 2000f, 400f, Loadouts.Ikki);
            shopSim.Spawn(1, s1, 2000f, 400f, Loadouts.Zenitsu);
            shopSim.StartMatch(s0, s1, Vector2.Zero);
            buyer.Gold = 20000;
            Assert.IsTrue(shopSim.IsInBaseShop(buyer));
            Assert.IsFalse(shopSim.BuyShopItem(buyer, ItemId.Squash), "Squash must only be obtainable from Kiritsugu's Black Market.");
            Assert.AreEqual(20000, buyer.Gold);
            Assert.IsFalse(buyer.HasItem(ItemId.Squash));
        }

        [Test]
        public void Squash_FollowsPvz5StageSequence_PiercesLvl1_AndFlattensVictim()
        {
            var sim = new Simulation();
            var owner = sim.Spawn(0, Vector2.Zero, 2000f, 400f, Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(200f, 0f), 2000f, 400f, Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 400f, Loadouts.Zenitsu);

            Assert.IsTrue(sim.TryAddItem(owner, ItemId.Squash));
            var plantPos = new Vector2(200f, 0f);
            Assert.IsTrue(sim.Apply(owner, Order.UseItem(0, plantPos)));
            StepSeconds(sim, 0.05f);

            var squash = FindSquash(sim);
            Assert.IsNotNull(squash);
            Assert.AreEqual(0f, sim.GetUnitVision(squash).MaxRadius);
            Assert.IsTrue(owner.Inventory[0].IsEmpty);

            var ab = SquashAbility.Of(squash);
            Assert.AreEqual(SquashStage.Armed, ab.Stage);

            // Ally on top of Squash must not trigger it; invisible enemy must not trigger it.
            enemy.Position = new Vector2(350f, 0f);
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5f);
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(SquashStage.Armed, ab.Stage);

            // Reveal enemy -> Looking ("Hm?!", 0.80 s — does NOT jump immediately).
            sim.Dispel(enemy, strong: false, buffs: true, debuffs: false);
            StepSeconds(sim, 0.16f);
            Assert.AreEqual(SquashStage.Looking, ab.Stage);
            Assert.AreEqual(enemy.Id, ab.TargetUnitId);

            // Still Looking halfway through the 0.80 s reaction pause (has not jumped yet).
            StepSeconds(sim, 0.40f);
            Assert.AreEqual(SquashStage.Looking, ab.Stage);
            Assert.Less(Vector2.Distance(plantPos, squash.Position), 1f, "Squash must remain planted during Looking reaction.");

            // Give enemy LVL 3 defense -> Squashes have no LVL, so defense must not block the slam.
            sim.ApplyDefense(enemy, enemy, 3, 5f, 360f, ParryKind.None, persistent: true);

            // Looking finishes -> PreLaunch (0.45 s coil crouch).
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(SquashStage.PreLaunch, ab.Stage);

            // PreLaunch finishes -> Rising (0.50 s leap over target).
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(SquashStage.Rising, ab.Stage);

            // Rising finishes -> Falling (0.20 s vertical drop).
            StepSeconds(sim, 0.50f);
            Assert.AreEqual(SquashStage.Falling, ab.Stage);

            // Falling finishes -> Slammed impact (LVL 2 crush + SquashFlattenedModifier pancake).
            float enemyHpBefore = enemy.Health;
            float allyHpBefore = ally.Health;
            StepSeconds(sim, 0.35f);
            Assert.AreEqual(SquashStage.Slammed, ab.Stage);
            Assert.Less(enemy.Health, enemyHpBefore - 500f);
            Assert.IsTrue(enemy.IsStunned);
            Assert.IsNotNull(SquashFlattenedModifier.Of(enemy), "Squash slam must flatten victim with SquashFlattenedModifier.");
            Assert.AreEqual(allyHpBefore, ally.Health, 0.01f);

            // Dispel cleanly removes SquashFlattenedModifier (and un-stuns).
            sim.Dispel(enemy, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(SquashFlattenedModifier.Of(enemy));
            Assert.IsFalse(enemy.IsStunned);

            // After 0.38 s Slammed hold, Squash despawns quickly so the pancaked victim stays exposed.
            StepSeconds(sim, 0.45f);
            Assert.IsFalse(squash.IsAlive);
        }

        [Test]
        public void Squash_DodgeableAfterTakeoff_AndRespectsMaxJumpRange()
        {
            var sim = new Simulation();
            var owner = sim.Spawn(0, Vector2.Zero, 2000f, 400f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 400f, Loadouts.Zenitsu);

            Assert.IsTrue(sim.TryAddItem(owner, ItemId.Squash));
            Assert.IsTrue(sim.Apply(owner, Order.UseItem(0, new Vector2(180f, 0f))));
            StepSeconds(sim, 1.45f); // Past initial scan (0.12) + Looking (0.80) + PreLaunch (0.45) -> Rising

            var squash = FindSquash(sim);
            var ab = SquashAbility.Of(squash);
            Assert.AreEqual(SquashStage.Rising, ab.Stage);

            // Enemy moves into outer splash ring (125..240 u) after takeoff -> splash stun & lower damage, NO pancake flatten.
            enemy.Position = ab.LandPosition + new Vector2(180f, 0f);
            float hpBefore = enemy.Health;
            StepSeconds(sim, 0.90f);
            Assert.Less(enemy.Health, hpBefore - 200f, "Outer splash must deal reduced damage.");
            Assert.Greater(enemy.Health, hpBefore - 500f, "Outer splash must deal less damage than direct hit.");
            Assert.IsTrue(enemy.IsStunned, "Outer splash must still stun.");
            Assert.IsNull(SquashFlattenedModifier.Of(enemy), "Outer splash must NOT flatten enemy into a pancake.");

            bool sawSplashCue = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.ItemEffect && (ItemId)sim.Events[i].AbilityIndex == ItemId.Squash && sim.Events[i].SecondaryId == 2)
                    sawSplashCue = true;
            Assert.IsTrue(sawSplashCue, "Non-direct landing must emit SecondaryId == 2 (ground crack + rings).");
        }

        [Test]
        public void Squash_SnapshotRoundTrip_PreservesSquashAndFlattenedModifier()
        {
            var server = new Simulation();
            var owner = server.Spawn(0, Vector2.Zero, 2000f, 400f, Loadouts.Ikki);
            var enemy = server.Spawn(1, new Vector2(300f, 40f), 2000f, 400f, Loadouts.Zenitsu);
            Assert.IsTrue(server.TryAddItem(owner, ItemId.Squash));
            Assert.IsTrue(server.Apply(owner, Order.UseItem(0, new Vector2(160f, 0f))));
            StepSeconds(server, 2.25f); // Just landed (0.12 + 0.80 + 0.45 + 0.50 + 0.28 = 2.15 s -> Slammed)

            var squash = FindSquash(server);
            var ab = SquashAbility.Of(squash);
            Assert.AreEqual(SquashStage.Slammed, ab.Stage);
            Assert.IsNotNull(SquashFlattenedModifier.Of(enemy));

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

            var mirroredSquash = mirror.GetUnit(squash.Id);
            var mirroredAb = SquashAbility.Of(mirroredSquash);
            Assert.IsNotNull(mirroredAb);
            Assert.AreEqual(SquashStage.Slammed, mirroredAb.Stage);
            Assert.AreEqual(ab.LandPosition.X, mirroredAb.LandPosition.X, 0.01f);
            var mirroredFlat = SquashFlattenedModifier.Of(mirror.GetUnit(enemy.Id));
            Assert.IsNotNull(mirroredFlat);
            Assert.AreEqual(1.8f, mirroredFlat.TotalDuration, 0.01f);

            bool sawMirroredDirectEvent = false;
            for (int i = 0; i < mirror.Events.Count; i++)
            {
                var ev = mirror.Events[i];
                if (ev.Kind == SimEventKind.ItemEffect && (ItemId)ev.AbilityIndex == ItemId.Squash && ev.SecondaryId == 3)
                    sawMirroredDirectEvent = true;
            }
            Assert.IsTrue(sawMirroredDirectEvent, "Direct Squash hit must emit SecondaryId == 3 and preserve it across snapshot round-trip.");
        }
    }
}
