using System;
using System.Collections.Generic;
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

        [Test]
        public void RealFuyuki_SpatialPropGrid_MatchesBruteForceAcrossPositionsAndRadii()
        {
            Assert.Greater(fuyukiNav.PropCount, 100, "Expected Fuyuki static props.");
            Assert.Greater(fuyukiNav.PropGridCols, 0);
            Assert.Greater(fuyukiNav.PropGridRows, 0);

            var props = fuyukiNav.Props;
            var centers = new List<Vector2>();
            for (int i = 0; i < props.Length; i += 15)
            {
                centers.Add(props[i].Position);
                if (i + 1 < props.Length)
                    centers.Add(0.5f * (props[i].Position + props[i + 1].Position));
            }
            centers.Add(Vector2.Zero);
            centers.Add(MapNavGrid.DuelArenaCenter);
            centers.Add(MapNavGrid.SnowArenaCenter);

            float[] radii = { 0f, 32f, 155f, 320f, 750f, 1600f };
            var seen = new HashSet<int>();
            var rawCellSet = new HashSet<int>();
            var gridIndices = fuyukiNav.PropGridIndices;

            for (int ci = 0; ci < centers.Count; ci++)
            {
                var pos = centers[ci];
                for (int ri = 0; ri < radii.Length; ri++)
                {
                    float r = radii[ri];
                    seen.Clear();
                    foreach (int p in fuyukiNav.QueryPropsInRadius(pos, r))
                        Assert.IsTrue(seen.Add(p), $"Duplicate prop index {p} emitted for center={pos}, radius={r}.");

                    // Cross-check low-level CSR cell range API produces the exact same unique index set.
                    rawCellSet.Clear();
                    if (fuyukiNav.TryGetPropCellBounds(pos, r, out int c0, out int r0, out int c1, out int r1))
                    {
                        for (int row = r0; row <= r1; row++)
                        for (int col = c0; col <= c1; col++)
                        {
                            fuyukiNav.PropGridCellRange(col, row, out int start, out int end);
                            for (int k = start; k < end; k++)
                                rawCellSet.Add(gridIndices[k]);
                        }
                    }
                    Assert.IsTrue(seen.SetEquals(rawCellSet),
                        $"QueryPropsInRadius and TryGetPropCellBounds/PropGridCellRange diverged at {pos}, r={r}.");

                    // Every prop whose footprint AABB or circular reach overlaps the query MUST be returned.
                    float qMinX = pos.X - r, qMaxX = pos.X + r;
                    float qMinY = pos.Y - r, qMaxY = pos.Y + r;
                    for (int i = 0; i < props.Length; i++)
                    {
                        var pr = props[i];
                        float ext = pr.SpatialExtent;
                        bool aabbOverlap = pr.Position.X + ext >= qMinX && pr.Position.X - ext <= qMaxX
                            && pr.Position.Y + ext >= qMinY && pr.Position.Y - ext <= qMaxY;
                        if (aabbOverlap)
                            Assert.IsTrue(seen.Contains(i), $"Spatial grid missed prop #{i} ({pr.Kind}) at {pr.Position} for query ({pos}, r={r}).");
                    }
                }
            }

            // Off-arena zones with no baked props must early-out cleanly with zero candidates.
            int duelCount = 0;
            foreach (int _ in fuyukiNav.QueryPropsInRadius(MapNavGrid.DuelArenaCenter, 155f)) duelCount++;
            Assert.AreEqual(0, duelCount, "Duel arena has no static props and should return zero spatial candidates.");
        }

        [Test]
        public void SpatialPropGrid_SegmentAndKnockbackTieBreaking_MatchesLinearIndexOrder()
        {
            const int w = 32, h = 16;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int i = 0; i < w * h; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);

            // Anchor MinX = -121 via an ignored Manhole so cell col 0 covers [-121, 391) and col 1 covers [391, 903).
            // Prop #1 sits strictly in col 0 (X=320) and prop #0 strictly in col 1 (X=460), symmetric about X=390.
            // A segment along X=390 visits col 0 (prop #1) BEFORE col 1 (prop #0), yet both hit at exact equal t and d2.
            nav.SetProps(new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(460f, 500f), 0f, 0f, 60f, 60f, 60f, 135f),
                new MapPropDef(1, MapPropKind.Car, new Vector2(320f, 500f), 0f, 0f, 60f, 60f, 60f, 135f),
                new MapPropDef(2, MapPropKind.Manhole, new Vector2(-100f, 500f), 0f, 0f, 20f, 20f, 20f, 14f),
            });

            var segFrom = new Vector2(390f, 350f);
            var segTo = new Vector2(390f, 550f);
            var visitOrder = new List<int>();
            foreach (int p in nav.QueryPropsInBounds(390f - 32f, 350f - 32f, 390f + 32f, 550f + 32f))
                visitOrder.Add(p);
            int idx1 = visitOrder.IndexOf(1);
            int idx0 = visitOrder.IndexOf(0);
            Assert.GreaterOrEqual(idx1, 0, "Setup: spatial grid must contain prop #1.");
            Assert.GreaterOrEqual(idx0, 0, "Setup: spatial grid must contain prop #0.");
            Assert.Less(idx1, idx0,
                "Setup: spatial grid must visit prop #1 (earlier cell) before prop #0 (later cell).");

            var sim = new Simulation(isAuthority: true, nav: nav);
            Assert.IsTrue(sim.TryFindPropSegmentHit(segFrom, segTo, 24f, out int segHitId, out _, out _));
            Assert.AreEqual(0, segHitId,
                "Exact segment-hit ties across different spatial cells must pick the lower static prop index.");

            Assert.IsTrue(sim.TryFindKnockbackPropHit(segFrom, segTo, out int kbHitId, out _));
            Assert.AreEqual(0, kbHitId,
                "Exact knockback-hit ties across different spatial cells must pick the lower static prop index.");
        }

        [Test]
        public void DynamicOverlayPool_PrewarmRentReturnAndSimulationWarmup_ReusesCleanOverlay()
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
            for (int r = 5; r <= 6; r++)
            for (int c = 5; c <= 6; c++)
                flags[r * w + c] = MapNavGrid.NavDashPassable;

            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);
            nav.SetProps(new[]
            {
                new MapPropDef(0, MapPropKind.Car, new Vector2(6f * cell, 6f * cell), 0f, 0f, 75f, 64f, 64f, 135f),
            });

            Assert.AreEqual(0, nav.PooledDynamicOverlayCount);
            nav.PrewarmDynamicOverlay(1);
            Assert.AreEqual(1, nav.PooledDynamicOverlayCount);

            var rented1 = nav.RentDynamicOverlay();
            Assert.AreEqual(0, nav.PooledDynamicOverlayCount);
            Assert.IsFalse(rented1.IsCellTraversable(5, 5));

            var displacedMask = new ulong[MapNavGrid.StaticPropMaskWords];
            displacedMask[0] = 1UL;
            rented1.UnblockStaticPropFootprint(0, displacedMask);
            Assert.IsTrue(rented1.IsCellTraversable(5, 5), "Rented overlay must unblock displaced car cell.");
            Assert.IsFalse(nav.IsCellTraversable(5, 5), "Base nav must stay immutable.");

            nav.ReturnDynamicOverlay(rented1);
            Assert.AreEqual(1, nav.PooledDynamicOverlayCount);
            // Double-return must be ignored cleanly.
            nav.ReturnDynamicOverlay(rented1);
            Assert.AreEqual(1, nav.PooledDynamicOverlayCount);

            var rented2 = nav.RentDynamicOverlay();
            Assert.AreSame(rented1, rented2, "Pool must return the exact prewarmed/returned overlay instance.");
            Assert.IsFalse(rented2.IsCellTraversable(5, 5),
                "Returned overlay must have all dirty cells restored back to base state before reuse.");
            nav.ReturnDynamicOverlay(rented2);

            // End-to-end Simulation.WarmupNavigation + ReleaseDynamicOverlay reuse across two matches on real Fuyuki.
            var car = FindFirstProp(fuyukiNav, MapPropKind.Car);
            var sim1 = new Simulation(isAuthority: true, nav: fuyukiNav);
            sim1.WarmupNavigation();
            Assert.AreSame(fuyukiNav, sim1.Nav, "WarmupNavigation must not activate dynamic overlay before any prop moves.");
            Assert.IsNotNull(sim1.TakeMapPropForLaunch(car.Id, out _));
            var overlay1 = sim1.Nav;
            Assert.AreNotSame(fuyukiNav, overlay1);
            Assert.IsTrue(overlay1.IsWalkablePoint(car.Position.X, car.Position.Y));

            sim1.ReleaseDynamicOverlay();
            Assert.IsFalse(overlay1.IsWalkablePoint(car.Position.X, car.Position.Y),
                "ReleaseDynamicOverlay must reset mutated cells before returning overlay to pool.");

            var sim2 = new Simulation(isAuthority: true, nav: fuyukiNav);
            Assert.IsNotNull(sim2.TakeMapPropForLaunch(car.Id, out _));
            Assert.AreSame(overlay1, sim2.Nav,
                "Second Simulation must reuse the returned overlay instance with zero LOH reallocation.");
            Assert.IsTrue(sim2.Nav.IsWalkablePoint(car.Position.X, car.Position.Y));
            sim2.ReleaseDynamicOverlay();
        }

        [Test]
        public void NavPathfinder_Warmup_ProducesIdenticalPathsToColdPathfinder()
        {
            Assert.IsTrue(fuyukiNav.TryGetZoneWalkBounds(MapNavGrid.ZoneArena, out var min, out var max));
            var mid = 0.5f * (min + max);
            var samples = new[]
            {
                (fuyukiNav.NearestFree(new Vector2(mid.X - 1800f, mid.Y - 1200f), MapNavGrid.ZoneArena),
                 fuyukiNav.NearestFree(new Vector2(mid.X + 1800f, mid.Y + 1200f), MapNavGrid.ZoneArena)),
                (fuyukiNav.NearestFree(new Vector2(mid.X - 2400f, mid.Y + 900f), MapNavGrid.ZoneArena),
                 fuyukiNav.NearestFree(new Vector2(mid.X + 2100f, mid.Y - 1500f), MapNavGrid.ZoneArena)),
                (fuyukiNav.NearestFree(new Vector2(mid.X + 400f, mid.Y - 2200f), MapNavGrid.ZoneArena),
                 fuyukiNav.NearestFree(new Vector2(mid.X - 600f, mid.Y + 2200f), MapNavGrid.ZoneArena)),
                (fuyukiNav.NearestFree(mid, MapNavGrid.ZoneArena),
                 new Vector2(max.X + 4000f, max.Y + 4000f)), // exterior goal
            };

            var cold = new NavPathfinder();
            var warm = new NavPathfinder();
            warm.Warmup(fuyukiNav);

            var coldWaypoints = new List<Vector2>(32);
            var warmWaypoints = new List<Vector2>(32);
            int multiWaypointPaths = 0;

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < samples.Length; i++)
                {
                    var (start, goal) = samples[i];
                    bool coldOk = cold.FindPath(fuyukiNav, start, goal, coldWaypoints, out var coldFirst);
                    bool warmOk = warm.FindPath(fuyukiNav, start, goal, warmWaypoints, out var warmFirst);

                    Assert.AreEqual(coldOk, warmOk, $"Pass {pass} pair {i}: path found mismatch.");
                    Assert.AreEqual(coldFirst, warmFirst, $"Pass {pass} pair {i}: firstTarget mismatch.");
                    Assert.AreEqual(coldWaypoints.Count, warmWaypoints.Count, $"Pass {pass} pair {i}: waypoint count mismatch.");
                    for (int w = 0; w < coldWaypoints.Count; w++)
                        Assert.AreEqual(coldWaypoints[w], warmWaypoints[w], $"Pass {pass} pair {i} wp {w}: waypoint mismatch.");

                    if (warmWaypoints.Count > 0) multiWaypointPaths++;
                }
            }

            Assert.Greater(multiWaypointPaths, 0, "Expected at least one multi-waypoint A* path on Fuyuki to exercise search and parent reconstruction.");
        }
    }
}
