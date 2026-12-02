using System;
using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class DashSmallObstacleTests
    {
        MapNavGrid fuyukiNav;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            TestData.EnsureNpcLoaded();
            fuyukiNav = TestData.FuyukiNav();
        }

        static MapNavGrid BuildGrid(int w, int h, Action<byte[], byte[], float[], int, int> configure = null)
        {
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            int hw = w * 2, hh = h * 2;
            var heights = new float[hw * hh];
            for (int i = 0; i < w * h; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            configure?.Invoke(flags, zones, heights, hw, hh);
            return MapNavGrid.Create(w, h, cell, 0f, 0f, hw, hh, cell * 0.5f, flags, zones, heights);
        }

        static void SetCellHeight(float[] heights, int hw, int col, int row, float z)
        {
            int hc = col * 2, hr = row * 2;
            heights[hr * hw + hc] = z;
            heights[hr * hw + hc + 1] = z;
            heights[(hr + 1) * hw + hc] = z;
            heights[(hr + 1) * hw + hc + 1] = z;
        }

        static void Run(Simulation sim, double seconds)
        {
            int ticks = (int)Math.Ceiling(seconds * Simulation.TickRate);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static void PrimeVespaE2(Simulation sim, Unit vespa)
        {
            var e = VespaE.Of(vespa);
            var w = VespaW.Of(vespa);
            Assert.IsNotNull(e);
            Assert.IsNotNull(w);
            // Cast E three times with instant cooldown reset via W / direct reset to open Yellow Apic Stinger (E2).
            for (int i = 0; i < 3; i++)
            {
                e.CooldownRemaining = 0f;
                Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, vespa.Position + Vector2.UnitX * 200f)));
                Run(sim, 0.25);
            }
            Assert.IsInstanceOf<VespaEStinger>(sim.ActiveForm(vespa, 3), "E should swap to E2 (VespaEStinger) at 3 stacks");
        }

        [Test]
        public void VespaQ_Q2_E2_PassThroughSmallObjects_WhileWalkingRoutesAround()
        {
            // 24x9 open arena with:
            // - 1x1 pole at (7, 4)
            // - 2x2 vending machine at (10..11, 4..5)
            // - 2x2 standalone tree at (14..15, 4..5)
            var nav = BuildGrid(24, 9, (flags, _, _, _, _) =>
            {
                flags[4 * 24 + 7] = 0; // 1x1 pole
                for (int r = 4; r <= 5; r++)
                for (int c = 10; c <= 11; c++)
                    flags[r * 24 + c] = MapNavGrid.NavDashPassable; // 2x2 vending machine
                for (int r = 4; r <= 5; r++)
                for (int c = 14; c <= 15; c++)
                    flags[r * 24 + c] = MapNavGrid.NavWalkable | MapNavGrid.NavTree; // 2x2 tree
            });

            var start = nav.CellCenter(4, 4); // x = 288, y = 288
            var far = nav.CellCenter(17, 4);  // x = 1120, y = 288 (distance 832)

            // Walking still treats small objects as blocked.
            Assert.IsFalse(nav.TraceSegment(start, far, out _), "Walking trace must still stop at pole/vending/tree.");
            Assert.IsTrue(nav.TraceDashSegment(start, far, out _), "Dash trace must pass cleanly through pole, vending machine, and tree.");

            // Q1 (800u east) passes straight through pole + vending machine + tree to ~1088.
            var sim = new Simulation(isAuthority: true, nav: nav);
            var vespa = sim.Spawn(0, start, 1000f, 350f, Loadouts.Vespa);
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, far)));
            Run(sim, 0.45);
            Assert.IsNull(vespa.Dash);
            Assert.AreEqual(start.X + 800f, vespa.Position.X, 4f, "Vespa Q1 must fly full 800u through small obstacles.");
            Assert.IsTrue(nav.IsWalkablePoint(vespa.Position.X, vespa.Position.Y), "Vespa Q1 must end on walkable ground.");

            // Q2 (800u west, exact opposite of Q1) flies straight back through tree + vending machine + pole to start!
            Assert.IsInstanceOf<VespaQRecast>(sim.ActiveForm(vespa, 0));
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, far)));
            Run(sim, 0.40);
            Assert.IsNull(vespa.Dash);
            Assert.AreEqual(start.X, vespa.Position.X, 4f, "Vespa Q2 must fly full 800u back through small obstacles.");
            Assert.IsTrue(nav.IsWalkablePoint(vespa.Position.X, vespa.Position.Y));

            // E2 (600u east from x=224 -> x=824) flies straight through pole (448..512) + vending machine (640..768)!
            var e2Start = nav.CellCenter(3, 4); // x = 224
            var simE2 = new Simulation(isAuthority: true, nav: nav);
            var vespaE2 = simE2.Spawn(0, e2Start, 1000f, 350f, Loadouts.Vespa);
            PrimeVespaE2(simE2, vespaE2);
            vespaE2.Position = e2Start;
            Assert.IsTrue(simE2.Apply(vespaE2, Order.Cast(3, far)));
            Run(simE2, 0.85);
            Assert.IsNull(vespaE2.Dash);
            Assert.AreEqual(e2Start.X + 600f, vespaE2.Position.X, 4f, "Vespa E2 must fly full 600u through small obstacles.");
            Assert.IsTrue(nav.IsWalkablePoint(vespaE2.Position.X, vespaE2.Position.Y));
        }

        [Test]
        public void VespaQ_Q2_E2_StopAtLargeHouse_AndCannotClipAdjacentVendingMachineIntoHouse()
        {
            // 24x13 open arena with a 5x5 house at cols 10..14, rows 4..8 (25 cells, NavSightBlocked)
            // and a 2x2 NavDashPassable vending machine sitting flush on its west face (cols 8..9, rows 5..6).
            var nav = BuildGrid(24, 13, (flags, _, _, _, _) =>
            {
                for (int r = 4; r <= 8; r++)
                for (int c = 10; c <= 14; c++)
                    flags[r * 24 + c] = MapNavGrid.NavSightBlocked;
                for (int r = 5; r <= 6; r++)
                for (int c = 8; c <= 9; c++)
                    flags[r * 24 + c] = MapNavGrid.NavDashPassable;
            });

            // 1. Parallel dash along the sidewalk (north->south at col 9, x=608) passes through the vending machine next to the house!
            var sideStart = nav.CellCenter(9, 2);
            var sideEnd = nav.CellCenter(9, 10);
            Assert.IsFalse(nav.TraceSegment(sideStart, sideEnd, out _), "Walking is blocked by vending machine on sidewalk.");
            Assert.IsTrue(nav.TraceDashSegment(sideStart, sideEnd, out _), "Dash along sidewalk passes through vending machine flush against house.");

            // 2. Vespa Q1 heading straight east into the house MUST stop before x = 640 (col 10) and settle outside vending machine & house.
            var start = nav.CellCenter(5, 6); // x = 352
            var throughHouse = nav.CellCenter(18, 6); // x = 1184
            var sim = new Simulation(isAuthority: true, nav: nav);
            var vespa = sim.Spawn(0, start, 1000f, 350f, Loadouts.Vespa);
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(0, throughHouse)));
            Run(sim, 0.50);
            Assert.IsNull(vespa.Dash);
            Assert.Less(vespa.Position.X, 10f * nav.Cell, "Vespa Q1 must NOT pass through a 5x5 house.");
            Assert.IsTrue(nav.IsWalkablePoint(vespa.Position.X, vespa.Position.Y), "Vespa Q1 must settle onto walkable ground.");

            // 3. Vespa Q2 heading straight west into the house from the east side MUST stop east of x = 960 (col 15).
            var simQ2 = new Simulation(isAuthority: true, nav: nav);
            var vespaQ2 = simQ2.Spawn(0, nav.CellCenter(18, 6), 1000f, 350f, Loadouts.Vespa);
            // Q1 east (away from house), then Q2 west (into the house's east face at col 14, x=960)
            Assert.IsTrue(simQ2.Apply(vespaQ2, Order.Cast(0, nav.CellCenter(21, 6))));
            Run(simQ2, 0.45);
            vespaQ2.Position = nav.CellCenter(18, 6);
            Assert.IsTrue(simQ2.Apply(vespaQ2, Order.Cast(0, start)));
            Run(simQ2, 0.45);
            Assert.GreaterOrEqual(vespaQ2.Position.X, 15f * nav.Cell, "Vespa Q2 must NOT pass through the house.");
            Assert.IsTrue(nav.IsWalkablePoint(vespaQ2.Position.X, vespaQ2.Position.Y));

            // 4. Vespa E2 heading straight east into the house MUST stop before x = 640 (col 10).
            var simE2 = new Simulation(isAuthority: true, nav: nav);
            var vespaE2 = simE2.Spawn(0, start, 1000f, 350f, Loadouts.Vespa);
            PrimeVespaE2(simE2, vespaE2);
            vespaE2.Position = start;
            Assert.IsTrue(simE2.Apply(vespaE2, Order.Cast(3, throughHouse)));
            Run(simE2, 0.85);
            Assert.IsNull(vespaE2.Dash);
            Assert.Less(vespaE2.Position.X, 10f * nav.Cell, "Vespa E2 must NOT pass through a 5x5 house.");
            Assert.IsTrue(nav.IsWalkablePoint(vespaE2.Position.X, vespaE2.Position.Y));
        }

        [Test]
        public void DashEndingInsideSmallObstacle_SettlesSafelyOnWalkableGround_AndCliffStillBlocks()
        {
            // 16x7 arena: 2x2 vending machine at cols 10..11 (x=640..768) right where Vespa E2 (600u from x=96 -> x=696) ends!
            // Also a 128u cliff across col 13 with a 1x1 NavDashPassable post on col 12: cliff must still block!
            var nav = BuildGrid(16, 7, (flags, _, heights, hw, _) =>
            {
                for (int r = 2; r <= 3; r++)
                for (int c = 10; c <= 11; c++)
                    flags[r * 16 + c] = MapNavGrid.NavDashPassable;

                flags[5 * 16 + 12] = MapNavGrid.NavDashPassable;
                for (int r = 0; r < 7; r++)
                for (int c = 13; c < 16; c++)
                    SetCellHeight(heights, hw, c, r, 128f);
            });

            // Ending inside the 2x2 vending machine settles cleanly to walkable ground near x=696.
            var sim = new Simulation(isAuthority: true, nav: nav);
            var vespa = sim.Spawn(0, new Vector2(96f, 224f), 1000f, 350f, Loadouts.Vespa);
            PrimeVespaE2(sim, vespa);
            vespa.Position = new Vector2(96f, 224f);
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(3, new Vector2(900f, 224f))));
            Run(sim, 0.85);
            Assert.IsNull(vespa.Dash);
            Assert.IsTrue(nav.IsWalkablePoint(vespa.Position.X, vespa.Position.Y), "Must settle out of small obstacle when dash ends inside it.");
            Assert.Greater(vespa.Position.X, 550f, "Must settle near the destination, not abort at the start.");

            // Cliff at col 13 still blocks dash even with a NavDashPassable post directly at col 12!
            var cliffFrom = nav.CellCenter(10, 5);
            var cliffTo = nav.CellCenter(14, 5);
            Assert.IsFalse(nav.TraceDashSegment(cliffFrom, cliffTo, out var safeCliff), "128u cliff must still block dash.");
            Assert.Less(safeCliff.X, 13f * nav.Cell);
            Assert.AreEqual(0f, nav.GroundHeight(safeCliff.X, safeCliff.Y), 2f);
        }

        [Test]
        public void RealFuyuki_VespaQ_Q2_E2_PassThroughVendingMachineAndPole_AndStopAtHouse()
        {
            Assert.IsNotNull(fuyukiNav);
            Assert.IsTrue(fuyukiNav.IsLoaded);

            // 1. Real Fuyuki vending machine at (3040, 5472..5536): walk blocked, Vespa Q1/Q2/E2 fly right through!
            var vendingSouth = new Vector2(3040f, 5180f);
            var vendingNorth = new Vector2(3040f, 5980f);
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(vendingSouth.X, vendingSouth.Y));
            Assert.IsFalse(fuyukiNav.TraceSegment(vendingSouth, new Vector2(3040f, 5780f), out _), "Walking must still be blocked by Fuyuki vending machine.");
            Assert.IsTrue(fuyukiNav.TraceDashSegment(vendingSouth, new Vector2(3040f, 5780f), out _), "Dash must pass through Fuyuki vending machine.");

            var simV = new Simulation(isAuthority: true, nav: fuyukiNav);
            var vV = simV.Spawn(0, vendingSouth, 1000f, 350f, Loadouts.Vespa);
            Assert.IsTrue(simV.Apply(vV, Order.Cast(0, vendingNorth)));
            Run(simV, 0.45);
            Assert.Greater(vV.Position.Y, 5650f, "Vespa Q1 must pass through real Fuyuki vending machine.");
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(vV.Position.X, vV.Position.Y));

            // Q2 flies back south through the exact same vending machine!
            Assert.IsInstanceOf<VespaQRecast>(simV.ActiveForm(vV, 0));
            Assert.IsTrue(simV.Apply(vV, Order.Cast(0, vendingNorth)));
            Run(simV, 0.45);
            Assert.Less(vV.Position.Y, 5350f, "Vespa Q2 must pass back through real Fuyuki vending machine.");
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(vV.Position.X, vV.Position.Y));

            // 2. Real Fuyuki street pole o_harincity_0_37 at (4256, 1760): walk blocked, Vespa E2 flies straight through!
            var poleSouth = new Vector2(4256f, 1460f);
            var poleNorth = new Vector2(4256f, 2060f);
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(poleSouth.X, poleSouth.Y));
            Assert.IsFalse(fuyukiNav.TraceSegment(poleSouth, poleNorth, out _), "Walking must still be blocked by Fuyuki street pole.");
            Assert.IsTrue(fuyukiNav.TraceDashSegment(poleSouth, poleNorth, out _), "Dash must pass through Fuyuki street pole.");

            var simP = new Simulation(isAuthority: true, nav: fuyukiNav);
            var vP = simP.Spawn(0, poleSouth, 1000f, 350f, Loadouts.Vespa);
            PrimeVespaE2(simP, vP);
            vP.Position = poleSouth;
            Assert.IsTrue(simP.Apply(vP, Order.Cast(3, poleNorth)));
            Run(simP, 0.85);
            Assert.Greater(vP.Position.Y, 1950f, "Vespa E2 must fly straight through real Fuyuki street pole.");
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(vP.Position.X, vP.Position.Y));

            // 3. Real Fuyuki house o_jp_mansion_40 centered at (4960, 3744): Vespa Q1 and E2 from east street (5350, 3744) MUST stop at house wall!
            var houseEast = new Vector2(5350f, 3744f);
            var houseWest = new Vector2(4550f, 3744f);
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(houseEast.X, houseEast.Y));
            Assert.IsFalse(fuyukiNav.TraceDashSegment(houseEast, houseWest, out var houseStop), "Real Fuyuki house must block TraceDashSegment.");
            Assert.Greater(houseStop.X, 5050f);

            var simH = new Simulation(isAuthority: true, nav: fuyukiNav);
            var vH = simH.Spawn(0, houseEast, 1000f, 350f, Loadouts.Vespa);
            Assert.IsTrue(simH.Apply(vH, Order.Cast(0, houseWest)));
            Run(simH, 0.45);
            Assert.Greater(vH.Position.X, 5050f, "Vespa Q1 must stop at real Fuyuki house wall.");
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(vH.Position.X, vH.Position.Y));

            var simHE2 = new Simulation(isAuthority: true, nav: fuyukiNav);
            var vHE2 = simHE2.Spawn(0, houseEast, 1000f, 350f, Loadouts.Vespa);
            PrimeVespaE2(simHE2, vHE2);
            vHE2.Position = houseEast;
            Assert.IsTrue(simHE2.Apply(vHE2, Order.Cast(3, houseWest)));
            Run(simHE2, 0.85);
            Assert.Greater(vHE2.Position.X, 5050f, "Vespa E2 must stop at real Fuyuki house wall.");
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(vHE2.Position.X, vHE2.Position.Y));

            // 4. Real Fuyuki Ryuudou forecourt bench (-7330, 620) next to Stair_17b: walk blocked, Vespa Q1/Q2 fly straight through!
            var benchSouth = new Vector2(-7330f, 350f);
            var benchNorth = new Vector2(-7330f, 1150f);
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(benchSouth.X, benchSouth.Y));
            Assert.IsFalse(fuyukiNav.TraceSegment(benchSouth, new Vector2(-7330f, 880f), out _), "Walking must still be blocked by Ryuudou bench.");
            Assert.IsTrue(fuyukiNav.TraceDashSegment(benchSouth, new Vector2(-7330f, 880f), out _), "Dash must pass through Ryuudou bench.");

            var simB = new Simulation(isAuthority: true, nav: fuyukiNav);
            var vB = simB.Spawn(0, benchSouth, 1000f, 350f, Loadouts.Vespa);
            Assert.IsTrue(simB.Apply(vB, Order.Cast(0, benchNorth)));
            Run(simB, 0.45);
            Assert.Greater(vB.Position.Y, 900f, "Vespa Q1 must dash straight through Ryuudou bench.");
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(vB.Position.X, vB.Position.Y));

            // 5. Real Fuyuki central bridge flowerbeds (y=2400): walk blocked, dash flies along flowerbed while outer railing still blocks falling into river!
            var bridgeWest = new Vector2(-280f, 2400f);
            var bridgeEast = new Vector2(520f, 2400f);
            Assert.IsFalse(fuyukiNav.TraceSegment(bridgeWest, bridgeEast, out _), "Walking must still be blocked by bridge flowerbeds.");
            Assert.IsTrue(fuyukiNav.TraceDashSegment(bridgeWest, bridgeEast, out _), "Dash must pass through bridge flowerbeds.");
            Assert.IsFalse(fuyukiNav.TraceDashSegment(new Vector2(950f, 2200f), new Vector2(950f, 2700f), out var bridgeEdgeStop),
                "Bridge outer railing/drop must still prevent dashing off the bridge into the river.");
            Assert.AreEqual(368f, fuyukiNav.GroundHeight(bridgeEdgeStop.X, bridgeEdgeStop.Y), 8f);
        }

        [Test]
        public void NavDashPassable_RoundTripsThroughFnavBinary()
        {
            var nav = BuildGrid(5, 5, (flags, _, _, _, _) =>
            {
                flags[2 * 5 + 2] = MapNavGrid.NavDashPassable;
            });

            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                nav.WriteBytes(bw);
                bytes = ms.ToArray();
            }

            var loaded = new MapNavGrid();
            Assert.IsTrue(loaded.TryLoadBytes(bytes, out var err), err);
            Assert.AreEqual(MapNavGrid.NavDashPassable, loaded.Flags[2 * 5 + 2]);
            Assert.IsFalse(loaded.IsCellTraversable(2, 2));
            Assert.IsTrue(loaded.IsCellDashTraversable(2, 2));
        }
    }
}
