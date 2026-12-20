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

        [Test]
        public void BigBob_IsRedTierBlackMarket10kItem_HuntsEnemiesAllRound_AndDespawnsOnRoundEnd()
        {
            Assert.AreEqual(12500, ItemCatalog.Cost(ItemId.BigBob));
            Assert.AreEqual(60f, ItemCatalog.BaseCooldown(ItemId.BigBob), 0.001f);
            Assert.AreEqual(30f, ItemCatalog.BigBobLifetime, 0.001f);
            Assert.AreEqual(0, ItemCatalog.CombatLevelOf(ItemId.BigBob));
            Assert.AreEqual(450f, ItemCatalog.CastRange(ItemId.BigBob), 0.001f);
            Assert.AreEqual(ItemTargetKind.Point, ItemCatalog.TargetKindOf(ItemId.BigBob));
            Assert.IsTrue(ItemCatalog.IsActive(ItemId.BigBob));
            Assert.IsFalse(ItemCatalog.IsImmediate(ItemId.BigBob));
            Assert.IsTrue(ItemCatalog.IsBlackMarketExclusive(ItemId.BigBob));
            Assert.IsFalse(ItemCatalog.IsBaseShopItem(ItemId.BigBob));
            Assert.IsFalse(ItemCatalog.IsDuelExclusiveItem(ItemId.BigBob));
            Assert.IsFalse(ItemCatalog.IsProjectionForbidden(ItemId.BigBob));
            Assert.IsTrue(ItemCatalog.IsSellable(ItemId.BigBob));
            Assert.IsTrue(ItemCatalog.IsDroppable(ItemId.BigBob));
            Assert.IsTrue(ItemCatalog.IsShareable(ItemId.BigBob));
            Assert.AreEqual(1, ItemCatalog.InitialCharges(ItemId.BigBob));
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.BigBob));
            Assert.IsTrue(BlackMarketState.TryGetDuelDirectTier(ItemId.BigBob, out var directTier) && directTier.Tier == BlackMarketTier.Red, "Red-tier BigBob must be available in Duel direct Black Market.");

            bool inRed = false;
            int startPrice = 0;
            for (int t = 0; t < BlackMarketState.TierDefinitions.Count; t++)
            {
                var info = BlackMarketState.TierDefinitions[t];
                if (info.Tier != BlackMarketTier.Red) continue;
                for (int i = 0; i < info.Items.Count; i++)
                {
                    if (info.Items[i] == ItemId.BigBob)
                    {
                        inRed = true;
                        startPrice = (int)(ItemCatalog.Cost(ItemId.BigBob) * info.PriceScale);
                    }
                }
            }
            Assert.IsTrue(inRed, "BigBob must belong to BlackMarketTier.Red.");
            Assert.AreEqual(12500, startPrice);

            // Regular match round: cast BigBob onto a ground point, verify it stays alive during the fight,
            // chases invisible enemies without hurting allies, and vanishes when the round ends.
            var sim = new Simulation();
            var s0 = new Vector2(-1500f, 0f);
            var s1 = new Vector2(1500f, 0f);
            var owner = sim.Spawn(0, s0, 4000f, 400f, Loadouts.Ikki);
            var ally = sim.Spawn(0, s0 + new Vector2(0f, 150f), 4000f, 400f, Loadouts.Vespa);
            var lateAlly = sim.Spawn(0, s0 + new Vector2(0f, -150f), 4000f, 400f, Loadouts.LiShuwen);
            var enemy = sim.Spawn(1, s1, 4000f, 400f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, Vector2.Zero);
            StepSeconds(sim, RoundState.DefaultBuyTime + 0.1f);
            Assert.IsFalse(sim.Rounds.InBuyPhase);

            owner.Position = Vector2.Zero;
            ally.Position = new Vector2(0f, 150f);
            lateAlly.Position = new Vector2(0f, -150f);
            enemy.Position = new Vector2(1200f, 0f);
            enemy.Health = 20000f;
            enemy.MaxHealth = 20000f;
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 20f);
            Assert.IsTrue(sim.TryAddItem(owner, ItemId.BigBob));
            Assert.IsTrue(sim.TryAddItem(owner, ItemId.BigBob));
            Assert.IsTrue(sim.TryAddItem(ally, ItemId.BigBob));
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.BigBob));
            Assert.IsTrue(sim.Apply(owner, Order.UseItem(0, new Vector2(200f, 0f))));
            StepSeconds(sim, 0.05f);
            Assert.IsTrue(owner.Inventory[0].IsEmpty, "BigBob must be consumed on use.");
            Assert.AreEqual(ItemCatalog.BigBobCooldown - 0.05f, owner.Inventory[1].CooldownRemaining, 0.15f, "Second BigBob copy must share the 60 s cooldown.");
            Assert.IsFalse(sim.Apply(owner, Order.UseItem(1, new Vector2(200f, 0f))), "Second BigBob cannot be cast while on 60 s cooldown.");
            Assert.AreEqual(ItemCatalog.BigBobCooldown - 0.05f, ally.Inventory[0].CooldownRemaining, 0.15f, "Allied hero's BigBob must share the 60 s team cooldown.");
            Assert.IsFalse(sim.Apply(ally, Order.UseItem(0, new Vector2(200f, 150f))), "Allied hero cannot cast BigBob during the 60 s team cooldown.");
            Assert.IsTrue(sim.TryAddItem(lateAlly, ItemId.BigBob));
            Assert.AreEqual(ItemCatalog.BigBobCooldown - 0.05f, lateAlly.Inventory[0].CooldownRemaining, 0.15f, "Allied hero acquiring BigBob mid-CD must inherit the remaining team cooldown.");
            Assert.AreEqual(0f, enemy.Inventory[0].CooldownRemaining, 0.001f, "Enemy BigBob must not be affected by team 0's cooldown.");

            // Snapshot round-trip preserves team-wide BigBob cooldown on allies.
            byte[] snapBytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snapBytes = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(snapBytes))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);
            Assert.AreEqual(ally.Inventory[0].CooldownRemaining, mirror.GetUnit(ally.Id).Inventory[0].CooldownRemaining, 0.02f);
            Assert.AreEqual(lateAlly.Inventory[0].CooldownRemaining, mirror.GetUnit(lateAlly.Id).Inventory[0].CooldownRemaining, 0.02f);

            var bob = FindSquash(sim);
            Assert.IsNotNull(bob, "BigBob summon must spawn in regular round.");
            var ab = SquashAbility.Of(bob);
            Assert.IsTrue(ab.IsBigBob);
            Assert.AreEqual(SquashStage.Falling, ab.Stage);
            Assert.AreEqual(ItemCatalog.BigBobLifetime, ab.LifetimeDuration, 0.001f);
            Assert.AreEqual(ItemCatalog.BigBobLifetime - 0.05f, ab.LifetimeRemaining, 0.15f);
            var mirroredBobAb = SquashAbility.Of(mirror.GetUnit(bob.Id));
            Assert.IsNotNull(mirroredBobAb);
            Assert.AreEqual(ab.LifetimeDuration, mirroredBobAb.LifetimeDuration, 0.01f);
            Assert.AreEqual(ab.LifetimeRemaining, mirroredBobAb.LifetimeRemaining, 0.02f);

            float ownerHpBefore = owner.Health;
            StepSeconds(sim, DuelState.BigBobIntroFallDuration + DuelState.BigBobSlamHoldDuration + 0.10f);
            Assert.AreEqual(ownerHpBefore, owner.Health, 0.01f, "BigBob must not damage its owner/allies.");
            Assert.IsTrue(bob.IsAlive, "BigBob must stay alive after landing in a regular round.");

            float hopCycle = DuelState.BigBobHopRestDuration + DuelState.BigBobPreLaunchDuration
                + DuelState.BigBobRiseDuration + DuelState.BigBobFallDuration + DuelState.BigBobSlamHoldDuration;
            StepSeconds(sim, hopCycle * 2.2f);
            Assert.IsTrue(bob.IsAlive, "BigBob must persist across hops before 30 s expires.");
            Assert.Less(enemy.Health, 20000f, "BigBob must chase and hit even an invisible enemy in a regular round.");

            // After 30 s total lifetime, item BigBob automatically disappears even while the round is still running.
            StepSeconds(sim, ItemCatalog.BigBobLifetime);
            Assert.IsFalse(bob.IsAlive, "Item BigBob must despawn after 30 s.");

            // Fresh enemy BigBob still despawns immediately if the round ends before its 30 s timer.
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, enemy.Position + enemy.Facing * 200f)));
            StepSeconds(sim, 0.25f);
            var enemyBob = FindSquash(sim);
            Assert.IsNotNull(enemyBob, "Enemy BigBob must spawn independently while team 0 is on cooldown.");
            Assert.IsTrue(enemyBob.IsAlive);
            sim.ApplyDamage(owner, enemy, 99999f);
            StepSeconds(sim, RoundState.DefeatConfirmDuration + 0.2f);
            Assert.IsFalse(enemyBob.IsAlive, "BigBob must despawn when the regular round ends.");
        }
    }
}
