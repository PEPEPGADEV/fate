using System;
using System.IO;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class DynamicPropNavTests
    {
        MapNavGrid fuyukiNav;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            TestData.EnsureNpcLoaded();
            fuyukiNav = TestData.FuyukiNav();
        }

        static void Run(Simulation sim, double seconds)
        {
            int ticks = (int)Math.Ceiling(seconds * Simulation.TickRate);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static byte[] Snapshot(Simulation sim)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        static MapPropDef FindFirstProp(MapNavGrid nav, MapPropKind kind)
        {
            for (int i = 0; i < nav.PropCount; i++)
                if (nav.Props[i].Kind == kind) return nav.Props[i];
            Assert.Fail($"No {kind} prop found in Fuyuki nav.");
            return default;
        }

        [Test]
        public void RealFuyuki_CarLaunchedByMetalBat_UnblocksFootprint_AllowsWalk_AndPreservesBaseNav()
        {
            var car = FindFirstProp(fuyukiNav, MapPropKind.Car);
            Assert.IsFalse(fuyukiNav.IsWalkablePoint(car.Position.X, car.Position.Y),
                "Setup: untouched Fuyuki car must block walking on the base nav grid.");

            // Stand beside the car along its side axis (south/north for yaw=0, west/east for yaw=pi/2).
            var side = MathF.Abs(MathF.Sin(car.YawRad)) > 0.5f ? Vector2.UnitX : Vector2.UnitY;
            var start = fuyukiNav.NearestFree(car.Position - side * (car.HalfWidth + 110f), MapNavGrid.ZoneArena);
            var across = fuyukiNav.NearestFree(car.Position + side * (car.HalfWidth + 110f), MapNavGrid.ZoneArena);

            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var otherSim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var mb = sim.Spawn(0, start, 2000f, 350f, Loadouts.MetalBat);

            Assert.IsFalse(sim.Nav.TraceSegment(start, across, out _),
                "Before batting, walking straight through the parked car must be blocked.");

            // Swing Q toward the car to launch it away.
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, car.Position)));
            Run(sim, 0.35);

            var dp = sim.FindDynamicProp(car.Id);
            Assert.IsNotNull(dp, "Metal Bat Q must launch the parked car.");
            Assert.IsTrue(sim.Nav.IsWalkablePoint(car.Position.X, car.Position.Y),
                "Displaced car center must immediately become walkable.");
            Assert.Greater(sim.Nav.ComponentId(car.Position.X, car.Position.Y), 0,
                "Unblocked car cell must belong to a valid walkable component.");
            Assert.IsTrue(sim.Nav.TraceSegment(start, across, out _),
                "Straight walking segment across the cleared car spot must now be free.");

            // Base nav and other simulations sharing it must remain completely immutable.
            Assert.IsFalse(fuyukiNav.IsWalkablePoint(car.Position.X, car.Position.Y),
                "Shared base MapNavGrid must stay immutable.");
            Assert.IsFalse(otherSim.Nav.IsWalkablePoint(car.Position.X, car.Position.Y),
                "Another Simulation sharing the same base nav must still see the car as blocking.");

            // Hero can physically walk straight onto and past the car's former center.
            Assert.IsTrue(sim.Apply(mb, Order.Move(car.Position)));
            Run(sim, 1.0);
            Assert.Less(Vector2.Distance(mb.Position, car.Position), 20f,
                "Hero must be able to walk directly onto the spot where the car stood.");
        }

        [Test]
        public void RealFuyuki_AllThirteenCars_ClearCompletelyWithZeroLeftoverBlockedCells()
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            int carCount = 0;
            for (int i = 0; i < fuyukiNav.PropCount; i++)
            {
                if (fuyukiNav.Props[i].Kind != MapPropKind.Car) continue;
                carCount++;
                Assert.IsNotNull(sim.TakeMapPropForLaunch(i, out _));
            }
            Assert.GreaterOrEqual(carCount, 13, "Expected all baked Fuyuki cars.");

            for (int i = 0; i < fuyukiNav.PropCount; i++)
            {
                var car = fuyukiNav.Props[i];
                if (car.Kind != MapPropKind.Car) continue;
                Assert.IsTrue(sim.Nav.IsWalkablePoint(car.Position.X, car.Position.Y),
                    $"Car #{car.Id} center must become walkable after launch.");
                Assert.Greater(sim.Nav.ComponentId(car.Position.X, car.Position.Y), 0,
                    $"Car #{car.Id} must belong to a walkable component.");

                var side = MathF.Abs(MathF.Sin(car.YawRad)) > 0.5f ? Vector2.UnitX : Vector2.UnitY;
                var a = fuyukiNav.NearestFree(car.Position - side * (car.HalfWidth + 110f), MapNavGrid.ZoneArena);
                var b = fuyukiNav.NearestFree(car.Position + side * (car.HalfWidth + 110f), MapNavGrid.ZoneArena);
                Assert.IsTrue(sim.Nav.TraceSegment(a, b, out _),
                    $"Car #{car.Id} must leave zero impassable cells blocking straight traversal.");
            }
        }

        [Test]
        public void RealFuyuki_VendingMachineAgainstWall_ClearsOnlyPropCellsAndKeepsWallBlocked()
        {
            // Find a vending machine that sits beside a solid building wall (unwalkable & non-dashable cell adjacent).
            int chosenId = -1;
            int wallCol = -1, wallRow = -1;
            for (int i = 0; i < fuyukiNav.PropCount && chosenId < 0; i++)
            {
                var p = fuyukiNav.Props[i];
                if (p.Kind != MapPropKind.VendingMachine) continue;
                fuyukiNav.CellOf(p.Position.X, p.Position.Y, out int cc, out int cr);
                for (int dr = -2; dr <= 2 && chosenId < 0; dr++)
                for (int dc = -2; dc <= 2; dc++)
                {
                    int nc = cc + dc, nr = cr + dr;
                    if (nc < 0 || nr < 0 || nc >= fuyukiNav.Width || nr >= fuyukiNav.Height) continue;
                    if (!fuyukiNav.IsCellTraversable(nc, nr) && !fuyukiNav.IsCellDashTraversable(nc, nr))
                    {
                        chosenId = i;
                        wallCol = nc;
                        wallRow = nr;
                        break;
                    }
                }
            }
            Assert.GreaterOrEqual(chosenId, 0, "Expected at least one Fuyuki vending machine adjacent to a building wall.");

            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            Assert.IsNotNull(sim.TakeMapPropForLaunch(chosenId, out _));

            Assert.IsFalse(sim.Nav.IsCellTraversable(wallCol, wallRow),
                "Unblocking a wall-adjacent vending machine must never clear solid building wall cells.");
        }

        [Test]
        public void RealFuyuki_TreeDisplaced_UnblocksWalkabilityAndLineOfSight()
        {
            // Pick an arena tree sitting on walkable terrain (NavWalkable | NavTree).
            int treeId = -1;
            Vector2 treePos = default;
            for (int i = 0; i < fuyukiNav.PropCount; i++)
            {
                var p = fuyukiNav.Props[i];
                if (p.Kind != MapPropKind.Tree) continue;
                int idx = fuyukiNav.CellIndex(p.Position.X, p.Position.Y);
                if (idx < 0) continue;
                byte fl = fuyukiNav.Flags[idx];
                if ((fl & MapNavGrid.NavWalkable) != 0 && (fl & MapNavGrid.NavTree) != 0
                    && fuyukiNav.Zones[idx] == MapNavGrid.ZoneArena)
                {
                    // Ensure no second tree overlaps the exact same cell.
                    bool crowded = false;
                    for (int j = 0; j < fuyukiNav.PropCount; j++)
                    {
                        if (j == i || fuyukiNav.Props[j].Kind != MapPropKind.Tree) continue;
                        if (Vector2.Distance(p.Position, fuyukiNav.Props[j].Position) < fuyukiNav.Cell * 2.5f)
                        {
                            crowded = true;
                            break;
                        }
                    }
                    if (!crowded)
                    {
                        treeId = i;
                        treePos = p.Position;
                        break;
                    }
                }
            }
            Assert.GreaterOrEqual(treeId, 0, "Expected at least one isolated walkable arena tree in Fuyuki.");

            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            Assert.IsTrue(sim.Nav.HasTree(treePos.X, treePos.Y));
            Assert.IsFalse(sim.Nav.IsWalkablePoint(treePos.X, treePos.Y));

            Assert.IsNotNull(sim.TakeMapPropForLaunch(treeId, out _));

            Assert.IsFalse(sim.Nav.HasTree(treePos.X, treePos.Y), "Displaced tree must clear NavTree sight/walk blocker.");
            Assert.IsTrue(sim.Nav.IsWalkablePoint(treePos.X, treePos.Y), "Displaced tree trunk spot must become walkable.");
            Assert.IsTrue(fuyukiNav.HasTree(treePos.X, treePos.Y), "Base nav must retain original tree.");
        }

        [Test]
        public void DisplacedPropNav_SyncsAcrossSnapshots_AndRestoresOnRoundReset()
        {
            var car = FindFirstProp(fuyukiNav, MapPropKind.Car);
            var server = new Simulation(isAuthority: true, nav: fuyukiNav);
            var mirror = new Simulation(isAuthority: false, nav: fuyukiNav);

            Assert.IsNotNull(server.TakeMapPropForLaunch(car.Id, out _));
            Assert.IsTrue(server.Nav.IsWalkablePoint(car.Position.X, car.Position.Y));

            Restore(mirror, Snapshot(server));
            Assert.IsTrue(mirror.Nav.IsWalkablePoint(car.Position.X, car.Position.Y),
                "Client mirror reading snapshot must also unblock the displaced car footprint.");

            // Round reset restores props to origin -> original car hitbox returns on both server and mirror.
            server.ResetMapProps();
            Assert.IsFalse(server.Nav.IsWalkablePoint(car.Position.X, car.Position.Y),
                "Round reset must restore the car's original unwalkable nav footprint.");
            Assert.AreSame(fuyukiNav, server.Nav,
                "When no static props are displaced, Simulation.Nav must return the shared base grid.");

            Restore(mirror, Snapshot(server));
            Assert.IsFalse(mirror.Nav.IsWalkablePoint(car.Position.X, car.Position.Y),
                "Mirror reading post-reset snapshot must also restore the car's unwalkable footprint.");
        }

        [Test]
        public void OverlappingProps_KeepSharedCellsBlockedUntilBothDisplaced()
        {
            const int w = 12, h = 12;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int i = 0; i < w * h; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            // Shared 2x2 NavDashPassable block at cols 5..6, rows 5..6 covered by two overlapping cars.
            for (int r = 5; r <= 6; r++)
            for (int c = 5; c <= 6; c++)
                flags[r * w + c] = MapNavGrid.NavDashPassable;

            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);
            var center = new Vector2(6f * cell, 6f * cell);
            nav.SetProps(new[]
            {
                new MapPropDef(0, MapPropKind.Car, center, 0f, 0f, 75f, 64f, 64f, 135f),
                new MapPropDef(1, MapPropKind.Car, center + new Vector2(8f, 0f), 0f, 0f, 75f, 64f, 64f, 135f),
            });

            var sim = new Simulation(isAuthority: true, nav: nav);
            Assert.IsFalse(sim.Nav.IsCellTraversable(5, 5));

            Assert.IsNotNull(sim.TakeMapPropForLaunch(0, out _));
            Assert.IsFalse(sim.Nav.IsCellTraversable(5, 5),
                "Shared cell must remain blocked while the overlapping second prop is still at origin.");

            Assert.IsNotNull(sim.TakeMapPropForLaunch(1, out _));
            Assert.IsTrue(sim.Nav.IsCellTraversable(5, 5),
                "Shared cell must become walkable once both overlapping props have moved.");
        }
    }
}
