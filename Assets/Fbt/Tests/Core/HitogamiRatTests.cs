using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class HitogamiRatTests
    {
        Simulation sim;
        MapNavGrid nav;
        MapBuildingDef building;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            nav = CreateArenaWithBuilding();
            sim = new Simulation { Nav = nav };
            Assert.AreEqual(1, nav.BuildingCount);
            building = nav.GetBuilding(0);
            Assert.IsNotNull(building);
        }

        // 48x48 walkable arena (cell=64, origin=(-1536,-1536)) with one 4x4 NavSightBlocked building at center [-128..128]^2.
        static MapNavGrid CreateArenaWithBuilding()
        {
            const int W = 48;
            const int H = 48;
            const float Cell = 64f;
            const float Ox = -W * 0.5f * Cell;
            const float Oy = -H * 0.5f * Cell;
            var flags = new byte[W * H];
            var zones = new byte[W * H];
            var heights = new float[W * H];
            for (int r = 0; r < H; r++)
            for (int c = 0; c < W; c++)
            {
                int idx = r * W + c;
                bool isBuilding = c >= 22 && c <= 25 && r >= 22 && r <= 25;
                if (isBuilding)
                {
                    flags[idx] = MapNavGrid.NavSightBlocked;
                    zones[idx] = MapNavGrid.ZoneOutside;
                }
                else
                {
                    flags[idx] = MapNavGrid.NavWalkable;
                    zones[idx] = MapNavGrid.ZoneArena;
                }
            }
            return MapNavGrid.Create(W, H, Cell, Ox, Oy, W, H, Cell, flags, zones, heights);
        }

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
        public void HitogamiRat_InfestsBuildingHiddenFromEnemy_TriggersOnPassByChases2sInflatesExplodesAndPoisons()
        {
            Assert.AreEqual(4500, ItemCatalog.Cost(ItemId.HitogamiRat));
            Assert.IsFalse(ItemCatalog.IsBaseShopItem(ItemId.HitogamiRat));
            Assert.IsTrue(ItemCatalog.IsBlackMarketExclusive(ItemId.HitogamiRat));
            Assert.IsTrue(BlackMarketState.IsLotItem(ItemId.HitogamiRat));
            Assert.IsTrue(BlackMarketState.TryGetDuelDirectTier(ItemId.HitogamiRat, out var bmTier));
            Assert.AreEqual(BlackMarketTier.Purple, bmTier.Tier);
            Assert.AreEqual(4500, BlackMarketState.DuelDirectPrice(ItemId.HitogamiRat));
            Assert.AreEqual(450f, ItemCatalog.HitogamiRatExplosionRadius, 0.01f);
            Assert.AreEqual(460f, ItemCatalog.HitogamiRatMoveSpeed, 0.01f);
            Assert.AreEqual(3.0f, ItemCatalog.HitogamiRatChaseLifetime, 0.01f);
            Assert.AreEqual(5.0f, ItemCatalog.HitogamiRatPoisonDuration, 0.01f);
            Assert.AreEqual(35f, ItemCatalog.HitogamiRatPoisonDps * ItemCatalog.HitogamiRatPoisonTickInterval, 0.01f);
            Assert.AreEqual(ItemTargetKind.Building, ItemCatalog.TargetKindOf(ItemId.HitogamiRat));

            var caster = sim.Spawn(0, new Vector2(-320f, 0f), 2000f, 320f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            var bystander = sim.Spawn(1, new Vector2(680f, 0f), 2000f, 320f, Loadouts.Vespa);
            var farEnemy = sim.Spawn(1, new Vector2(1300f, 0f), 2000f, 320f, Loadouts.Vespa);

            Assert.IsTrue(sim.TryAddItem(caster, ItemId.HitogamiRat));
            Simulation.Face(caster, new Vector2(1f, 0f), instant: true);

            // Casting on open ground without a building must fail without consuming the item.
            Assert.IsFalse(sim.UseItem(caster, 0, new Vector2(-700f, -700f)));
            Assert.IsFalse(caster.Inventory[0].IsEmpty);

            // Infect the building.
            Assert.IsTrue(sim.UseItem(caster, 0, building.Center));
            Assert.IsTrue(caster.Inventory[0].IsEmpty, "Single-charge Hitogami Rat must be consumed on infest.");
            Assert.IsTrue(sim.HasTeamInfestedBuilding(caster.Team, building.Id));

            // Double-infecting the same building by the same team must be rejected.
            Assert.IsTrue(sim.TryAddItem(caster, ItemId.HitogamiRat));
            caster.ClearItemCooldowns();
            Assert.IsFalse(sim.UseItem(caster, 0, building.Center), "Cannot double-infect the same building by same team.");

            var rat = FindLiveRat();
            Assert.IsNotNull(rat, "Infecting a building must spawn the hidden rat trap.");
            var ratAb = HitogamiRatAbility.Of(rat);
            Assert.IsNotNull(ratAb);
            Assert.AreEqual(HitogamiRatStage.Infested, ratAb.Stage);
            Assert.AreEqual(building.Id, ratAb.BuildingId);
            Assert.AreEqual(0f, sim.GetUnitVision(rat).Radius, "Infected building must not grant vision.");
            Assert.IsTrue(sim.IsVisibleTo(rat, caster), "Allies must see their own infected building.");
            Assert.IsFalse(sim.IsVisibleTo(rat, enemy), "Enemies must not see the hidden rat inside the building.");

            // Snapshot round-trip while infested must match byte-for-byte.
            var infestBytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false) { Nav = nav };
            Restore(mirror, infestBytes);
            CollectionAssert.AreEqual(infestBytes, Snapshot(mirror));

            // Enemies far from the building must not trigger the trap.
            Run(0.5);
            Assert.AreEqual(HitogamiRatStage.Infested, ratAb.Stage);

            // Move enemy near the east wall of the building (wall at X = +128, enemy at X = +350 -> 222 u < 300 u).
            enemy.Position = new Vector2(350f, 0f);
            Run(0.15);
            Assert.AreEqual(HitogamiRatStage.Chasing, ratAb.Stage, "Passing near infected building must release the rat.");
            Assert.Greater(rat.Position.X, 128f, "Rat must emerge from the east wall facing the triggering enemy.");
            Assert.AreEqual(3.0f, ratAb.StageDuration, 0.01f, "Rat chase lifetime must be 3 seconds.");

            // Let rat run up to enemy, leap, and start inflating on head.
            Run(1.0);
            Assert.AreEqual(HitogamiRatStage.Inflating, ratAb.Stage, "Rat must reach enemy and start inflating.");
            Assert.IsFalse(enemy.IsStunned, "Sitting on enemy head must not stun.");

            // Move enemy while rat is inflating: rat must ride on enemy's exact position.
            sim.IssueMove(enemy, new Vector2(460f, 0f));
            Run(0.5);
            Assert.AreEqual(HitogamiRatStage.Inflating, ratAb.Stage);
            Assert.Less(Vector2.Distance(rat.Position, enemy.Position), 1f, "Inflating rat must stay locked to enemy position.");

            // Snapshot round-trip mid-inflation must match byte-for-byte.
            var midBytes = Snapshot(sim);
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
            Assert.IsNotNull(poison, "Explosion must apply 5-second poison debuff.");
            Assert.AreEqual(5f, poison.Remaining, 0.05f);
            Assert.AreEqual(35f, poison.DamagePerSecond * poison.TickInterval, 0.01f);
            Assert.IsNotNull(HitogamiPoisonModifier.Of(bystander), "Bystander in AoE must also be poisoned.");
            Assert.IsNull(HitogamiPoisonModifier.Of(farEnemy));

            // Run full 5 seconds of poison ticks and confirm poison deals full DoT and expires cleanly.
            float hpRightAfterBlast = enemy.Health;
            Run(5.2);
            Assert.IsNull(HitogamiPoisonModifier.Of(enemy), "Poison must expire after 5 s.");
            float expectedTotalPoison = ItemCatalog.HitogamiRatPoisonDps * ItemCatalog.HitogamiRatPoisonDuration * (1f - enemy.MagicResistance);
            float actualPoisonDealt = hpRightAfterBlast - enemy.Health;
            Assert.AreEqual(expectedTotalPoison, actualPoisonDealt, 45f, "5 s poison ticks must deal expected magical damage.");
        }

        [Test]
        public void HitogamiRat_ChaseExpiresAfter3SecondsIfTargetOutruns()
        {
            var caster = sim.Spawn(0, new Vector2(-320f, 0f), 2000f, 320f, Loadouts.Ikki);
            var runner = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            runner.MoveSpeed = 650f;

            Assert.IsTrue(sim.TryAddItem(caster, ItemId.HitogamiRat));
            Simulation.Face(caster, new Vector2(1f, 0f), instant: true);
            Assert.IsTrue(sim.UseItem(caster, 0, building.Center));

            // Trigger rat and immediately sprint away faster than the rat, keeping out of reach for the full 3 s.
            sim.IssueMove(runner, new Vector2(1400f, 0f));
            Run(0.15);
            var rat = FindLiveRat();
            Assert.IsNotNull(rat);
            var ratAb = HitogamiRatAbility.Of(rat);
            Assert.AreEqual(HitogamiRatStage.Chasing, ratAb.Stage);

            // Keep runner moving past the east edge along +Y so it does not stop before 3 s expires.
            Run(1.2);
            sim.IssueMove(runner, new Vector2(1400f, 1400f));
            Run(1.2);
            Assert.IsTrue(rat.IsAlive);
            Assert.AreEqual(HitogamiRatStage.Chasing, ratAb.Stage);

            // Must expire once 3.0 s chase lifetime completes.
            Run(0.8);
            Assert.IsFalse(rat.IsAlive, "Rat must despawn after 3 s chase if it cannot latch.");
            Assert.AreEqual(2000f, runner.Health, 0.01f);
            Assert.IsNull(HitogamiPoisonModifier.Of(runner));
        }

        [Test]
        public void HitogamiRat_RoundResetClearsInfestedBuilding()
        {
            var caster = sim.Spawn(0, new Vector2(-320f, 0f), 2000f, 320f, Loadouts.Ikki);
            Assert.IsTrue(sim.TryAddItem(caster, ItemId.HitogamiRat));
            Simulation.Face(caster, new Vector2(1f, 0f), instant: true);
            Assert.IsTrue(sim.UseItem(caster, 0, building.Center));
            Assert.IsTrue(sim.HasTeamInfestedBuilding(caster.Team, building.Id));

            var rat = FindLiveRat();
            Assert.IsNotNull(rat);
            HitogamiRatAbility.Of(rat).OnRoundReset(sim, rat);
            Assert.IsFalse(rat.IsAlive);
            Assert.IsFalse(sim.HasTeamInfestedBuilding(caster.Team, building.Id));
        }

        [Test]
        public void HitogamiRat_OutOfRangeWalksToBuilding_AndRespectsLevel2ShieldAndDispel()
        {
            Assert.AreEqual(2, ItemCatalog.CombatLevelOf(ItemId.HitogamiRat));

            // Start 900 u west of building edge (> 600 u cast range) so PendingItem walks up to infect.
            var caster = sim.Spawn(0, new Vector2(-1050f, 0f), 2000f, 400f, Loadouts.Ikki);
            var enemyLvl2 = sim.Spawn(1, new Vector2(340f, 0f), 2000f, 320f, Loadouts.Zenitsu);
            var enemyLvl1 = sim.Spawn(1, new Vector2(460f, 0f), 2000f, 320f, Loadouts.Vespa);

            Assert.IsTrue(sim.TryAddItem(caster, ItemId.HitogamiRat));
            Assert.IsTrue(sim.TryAddItem(enemyLvl1, ItemId.GuardCharm));
            Assert.IsTrue(sim.UseItem(caster, 0, building.Center));
            Assert.IsTrue(caster.HasPendingItem, "Out-of-range building cast must queue PendingItem walk-up.");

            Run(1.5);
            Assert.IsTrue(caster.Inventory[0].IsEmpty, "Hero must walk into cast range and infect the building.");

            // Wait until rat emerges, leaps, and is inflating.
            Run(1.4);
            var rat = FindLiveRat();
            Assert.IsNotNull(rat);
            Assert.AreEqual(HitogamiRatStage.Inflating, HitogamiRatAbility.Of(rat).Stage);

            sim.ApplyDefense(enemyLvl2, enemyLvl2, 2, 3.5f, 360f, ParryKind.None);
            Assert.IsTrue(sim.UseItem(enemyLvl1, 0));
            Run(3.5);
            Assert.IsFalse(rat.IsAlive, "Rat must have detonated.");
            Assert.AreEqual(2000f, enemyLvl2.Health, 0.01f, "LVL 2 shield must block LVL 2 rat explosion damage.");
            Assert.IsNull(HitogamiPoisonModifier.Of(enemyLvl2), "Blocked rat explosion must not apply poison.");
            Assert.Less(enemyLvl1.Health, 2000f, "LVL 2 rat explosion must pierce LVL 1 Guard Charm.");
            Assert.IsNotNull(HitogamiPoisonModifier.Of(enemyLvl1), "Pierced target must receive 10 s poison.");

            sim.Dispel(enemyLvl1, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(HitogamiPoisonModifier.Of(enemyLvl1), "Hitogami poison must be basic-dispellable.");
        }

        [Test]
        public void HitogamiPoison_TickInterruptsAirborneHeiW()
        {
            var caster = sim.Spawn(0, new Vector2(-400f, 0f), 2000f, 320f, Loadouts.Ikki);
            var hei = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 320f, Loadouts.Hei);
            Assert.AreEqual(0.25f, hei.MagicResistance, 0.001f);

            var w = HeiW.Of(hei);
            Assert.IsNotNull(w);
            int wIdx = -1;
            for (int i = 0; i < hei.Abilities.Count; i++)
                if (hei.Abilities[i] == w) { wIdx = i; break; }
            Assert.GreaterOrEqual(wIdx, 0);

            // Launch Hei onto building wall via W so he is airborne.
            Assert.IsTrue(sim.Apply(hei, Order.Cast(wIdx, building.Center)));
            Run(0.20);
            Assert.IsTrue(w.State != HeiGrappleState.Idle && w.State != HeiGrappleState.StunFall,
                $"Hei W must be active in flight before poison tick (state={w.State}).");

            // Apply Hitogami poison with default catalog stats (70 DPS / 0.5 s tick = 35 raw -> 26.25 post-MR >= 25).
            var poison = sim.ApplyModifier<HitogamiPoisonModifier>(hei, caster, ItemCatalog.HitogamiRatPoisonDuration);
            poison.TotalDuration = ItemCatalog.HitogamiRatPoisonDuration;
            poison.DamagePerSecond = ItemCatalog.HitogamiRatPoisonDps;
            poison.TickInterval = ItemCatalog.HitogamiRatPoisonTickInterval;
            poison.TickTimer = ItemCatalog.HitogamiRatPoisonTickInterval;

            Run(ItemCatalog.HitogamiRatPoisonTickInterval + 0.05);
            Assert.AreEqual(HeiGrappleState.StunFall, w.State,
                "Hitogami poison tick (26.25 post-MR >= 25) must interrupt Hei W into StunFall.");
        }
    }
}
