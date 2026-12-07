using System;
using System.Collections.Generic;
using NUnit.Framework;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public partial class MapNavigationTests
    {
        [Test]
        public void FuyukiNorthParkBridgesAndNEPortMatchBakedNav()
        {
            var nav = fuyukiNav;
            var leftSpawn = new Vec2(-5357.255f, 504.23538f);
            ushort mainComp = nav.ComponentId(leftSpawn.X, leftSpawn.Y);
            Assert.AreNotEqual(0, mainComp);

            // Raised North Park Bayfront Promenade (2.56 m) remains walkable and connected
            foreach (var p in new[] { new Vec2(-1550f, 7050f), new Vec2(-1632f, 7040f) })
            {
                Assert.IsTrue(nav.IsTraversable(p.X, p.Y), $"Bayfront promenade must be traversable at {p}.");
                Assert.AreEqual(mainComp, nav.ComponentId(p.X, p.Y), $"Bayfront promenade must connect to main arena at {p}.");
                Assert.That(nav.GroundHeight(p.X, p.Y), Is.InRange(235f, 280f));
            }

            // West & North canal stairs, Pipe Bridge, NE Shinto stairs, and Port Approach stairs
            Assert.IsTrue(nav.LineFree(new Vec2(50f, 4930f), new Vec2(-280f, 4930f)), "Stair_20_ParkBridgeWest must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(50f, 6980f), new Vec2(-280f, 6980f)), "Stair_21_ParkNorthWaterfront must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(840f, 6990f), new Vec2(1720f, 6990f)), "Rebuilt FuyukiPipeBridgeClean must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(2140f, 4920f), new Vec2(2460f, 4920f)), "Stair_04_NEBridgeEast must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(2800f, 6700f), new Vec2(2800f, 6380f)), "Straightened Stair_05_NEHarbor must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(6500f, 6860f), new Vec2(6500f, 6500f)), "Stair_18_NEPortApproach must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(4320f, 6950f), new Vec2(4640f, 6950f)), "Stair_19_NEHarborQuay must be passable.");

            // Industrial Port Logistics Apron corridor between Stair_19 and Stair_18
            Assert.IsTrue(nav.LineFree(new Vec2(4700f, 6930f), new Vec2(6450f, 6930f)), "NE Port Logistics Apron corridor must be unobstructed.");
            Assert.AreEqual(mainComp, nav.ComponentId(5600f, 6860f), "NE Port Logistics Apron must connect to main arena.");
            Assert.AreEqual(mainComp, nav.ComponentId(1280f, 6990f), "Pipe bridge deck must connect to main arena.");

            // NE Houses Stair_22 (2.56 -> 3.84 m) and unobstructed curved NE Shinto road & cleared plaza (2.56 m)
            Assert.IsTrue(nav.LineFree(new Vec2(6660f, 4020f), new Vec2(6980f, 4020f)), "Stair_22_NEHousesTerrace must be passable.");
            foreach (var p in new[] { new Vec2(5600f, 5200f), new Vec2(5950f, 5200f) })
            {
                Assert.IsTrue(nav.IsTraversable(p.X, p.Y), $"Curved NE Shinto road/plaza must be traversable at {p}.");
                Assert.That(nav.GroundHeight(p.X, p.Y), Is.InRange(240f, 275f));
            }
        }

        [Test]
        public void FuyukiRiverBankTerracedStairsArePassableWithoutOpeningRetainingWalls()
        {
            var nav = fuyukiNav;

            // SW terraced river bank (straight section, 45° bend, and diagonal section) + NW/SE/NE + Upper West terrace
            Assert.IsTrue(nav.LineFree(new Vec2(650f, 4000f), new Vec2(1200f, 4000f)), "SW river bank straight stairs must be passable across full width.");
            Assert.IsTrue(nav.LineFree(new Vec2(600f, 3300f), new Vec2(920f, 4000f)), "SW river bank 45-degree bend must not have a phantom seam wall.");
            Assert.IsTrue(nav.LineFree(new Vec2(350f, 3300f), new Vec2(700f, 3050f)), "SW river bank diagonal stairs top-to-water must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(700f, 6000f), new Vec2(1200f, 6000f)), "NW river bank stairs must be passable into river.");
            Assert.IsTrue(nav.LineFree(new Vec2(1850f, 4000f), new Vec2(1300f, 4000f)), "SE river bank stairs must be passable into river.");
            Assert.IsTrue(nav.LineFree(new Vec2(1850f, 6000f), new Vec2(1300f, 6000f)), "NE river bank stairs must be passable into river.");
            Assert.IsTrue(nav.LineFree(new Vec2(-550f, 3040f), new Vec2(-100f, 3040f)), "Upper West terrace stairs mid-section must be passable.");

            // Adjacent vertical concrete retaining walls must stay blocked
            Assert.IsFalse(nav.LineFree(new Vec2(700f, 4600f), new Vec2(1200f, 4600f)), "SW north retaining wall must stay blocked.");
            Assert.IsFalse(nav.LineFree(new Vec2(150f, 2900f), new Vec2(600f, 2900f)), "SW south retaining wall must stay blocked.");
            Assert.IsFalse(nav.LineFree(new Vec2(-300f, 3650f), new Vec2(0f, 3650f)), "Upper West north retaining wall must stay blocked.");
            Assert.IsFalse(nav.LineFree(new Vec2(700f, 6600f), new Vec2(1200f, 6600f)), "NW north retaining wall must stay blocked.");
        }

        [Test]
        [Category("Slow")]
        public void FuyukiRandomWalksAndHeldRmbNeverStick()
        {
            var nav = fuyukiNav;
            var leftSpawn = new Vec2(-5357.255f, 504.23538f);
            ushort mainComp = nav.ComponentId(leftSpawn.X, leftSpawn.Y);
            var walkCells = new List<(int c, int r)>();
            var edgeCells = new List<(int c, int r)>();
            for (int r = 0; r < nav.Height; r++)
            for (int c = 0; c < nav.Width; c++)
            {
                var pt = nav.CellCenter(c, r);
                if (nav.ZoneId(pt.X, pt.Y) != MapNavGrid.ZoneArena || nav.ComponentId(pt.X, pt.Y) != mainComp) continue;
                walkCells.Add((c, r));
                bool hasBlocked = false;
                for (int dy = -1; dy <= 1 && !hasBlocked; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && !nav.CanStepCells(c, r, c + dx, r + dy)) { hasBlocked = true; break; }
                if (hasBlocked) edgeCells.Add((c, r));
            }

            var rng = new Random(12345);
            int maxWalkTicks = TestTime.Ticks(65.0);
            for (int t = 0; t < 300; t++)
            {
                var sc = (t % 2 == 0) ? edgeCells[rng.Next(edgeCells.Count)] : walkCells[rng.Next(walkCells.Count)];
                var gc = (t % 3 == 0) ? edgeCells[rng.Next(edgeCells.Count)] : walkCells[rng.Next(walkCells.Count)];
                var sCenter = nav.CellCenter(sc.c, sc.r);
                var gCenter = nav.CellCenter(gc.c, gc.r);
                var sPos = nav.ClampPointInCell(sc.c, sc.r, new Vec2(sCenter.X + (float)(rng.NextDouble() - 0.5) * 62f, sCenter.Y + (float)(rng.NextDouble() - 0.5) * 62f));
                var gPos = nav.ClampPointInCell(gc.c, gc.r, new Vec2(gCenter.X + (float)(rng.NextDouble() - 0.5) * 62f, gCenter.Y + (float)(rng.NextDouble() - 0.5) * 62f));

                var sim = new Simulation(isAuthority: true, nav: nav);
                var hero = sim.Spawn(0, sPos, 1000f, 450f);
                Assert.IsTrue(sim.Apply(hero, Order.Move(gPos)));
                float prevH = nav.GroundHeight(hero.Position.X, hero.Position.Y);
                for (int i = 0; i < maxWalkTicks && hero.MoveTarget.HasValue; i++)
                {
                    sim.Step();
                    if (!nav.IsWalkablePoint(hero.Position.X, hero.Position.Y))
                        Assert.Fail($"Trial {t} entered blocked point at {hero.Position}");
                    float h = nav.GroundHeight(hero.Position.X, hero.Position.Y);
                    if (MathF.Abs(h - prevH) > MapNavGrid.MaxStepHeight + 1f)
                        Assert.Fail($"Trial {t} cliff jump {prevH} -> {h} at {hero.Position}");
                    prevH = h;
                }
                Assert.IsNull(hero.MoveTarget, $"Trial {t} timed out walking {sPos} -> {gPos}");
                Assert.LessOrEqual(Vec2.Distance(hero.Position, gPos), 8f, $"Trial {t} stopped early at {hero.Position} (goal {gPos})");
            }

            // Cross-map corner-to-corner pair exceeding SearchLimit=20000
            var longSim = new Simulation(isAuthority: true, nav: nav);
            var longStart = nav.NearestFree(new Vec2(-7940.3f, -1062.3f), MapNavGrid.ZoneArena);
            var longGoal = nav.NearestFree(new Vec2(3838.0f, 6571.4f), MapNavGrid.ZoneArena);
            var longHero = longSim.Spawn(0, longStart, 1000f, 450f);
            Assert.IsTrue(longSim.Apply(longHero, Order.Move(longGoal)));
            for (int i = 0; i < maxWalkTicks && longHero.MoveTarget.HasValue; i++) longSim.Step();
            Assert.IsNull(longHero.MoveTarget);
            Assert.LessOrEqual(Vec2.Distance(longHero.Position, longGoal), 8f);

            // 60 held-RMB jittered walks starting adjacent to walls
            int repeatInterval = Math.Max(1, TestTime.Ticks(0.05));
            for (int t = 0; t < 60; t++)
            {
                var sc = edgeCells[rng.Next(edgeCells.Count)];
                var gc = walkCells[rng.Next(walkCells.Count)];
                var sCenter = nav.CellCenter(sc.c, sc.r);
                var sPos = nav.ClampPointInCell(sc.c, sc.r, new Vec2(sCenter.X + (float)(rng.NextDouble() - 0.5) * 62f, sCenter.Y + (float)(rng.NextDouble() - 0.5) * 62f));
                var gPos = nav.CellCenter(gc.c, gc.r);
                var sim = new Simulation(isAuthority: true, nav: nav);
                var hero = sim.Spawn(0, sPos, 1000f, 450f);
                for (int i = 0; i < maxWalkTicks; i++)
                {
                    if (i % repeatInterval == 0)
                    {
                        var jitter = new Vec2((float)(rng.NextDouble() - 0.5) * 20f, (float)(rng.NextDouble() - 0.5) * 20f);
                        sim.Apply(hero, Order.Move(gPos + jitter));
                    }
                    sim.Step();
                    if (Vec2.Distance(hero.Position, gPos) < 32f) break;
                }
                Assert.LessOrEqual(Vec2.Distance(hero.Position, gPos), 40f, $"Held-RMB trial {t} stuck at {hero.Position} (goal {gPos})");
            }
        }

        [Test]
        public void TraceSegment_DoesNotTunnelPastCornerMargin()
        {
            // Exact corner from Fuyuki bridge where 16u step sampling previously tunneled past the corner margin.
            var start = new Vec2(-945.1f, 2615.5f);
            var target = new Vec2(-2400f, 1568f);
            bool fullFree = fuyukiNav.LineFree(start, target);
            var step = start + Vec2.Normalize(target - start) * TestTime.PerTick(450f);
            bool stepFree = fuyukiNav.TraceSegment(start, step, out _);
            Assert.AreEqual(fullFree, stepFree, "LineFree must agree with per-tick TraceSegment across corner margins.");

            // Synthetic convex corner: 3x3 grid with (0,2) blocked and center (1,1) walkable.
            var nav = BuildGrid(3, 3, configure: (flags, _, _, _, _) => flags[2 * 3 + 0] = 0);
            var from = new Vec2(72f, 120f);
            var to = new Vec2(56f, 136f);
            Assert.IsFalse(nav.LineFree(from, to), "Segment cutting through convex NW corner margin at (64,128) must be blocked.");
        }

        [Test]
        public void WalkFromWallAdjacentCornerAndToWallAdjacentGoal_NeverSticks()
        {
            // 5x5 grid with wall blocks along col 2 rows 0..1 and corner obstacle at (3,3).
            var nav = BuildGrid(5, 5, configure: (flags, _, _, _, _) =>
            {
                flags[0 * 5 + 2] = 0;
                flags[1 * 5 + 2] = 0;
                flags[3 * 5 + 3] = 0;
            });
            var sim = new Simulation(isAuthority: true, nav: nav);
            var start = nav.ClampPointInCell(1, 0, new Vec2(127f, 10f));
            var goal = nav.ClampPointInCell(3, 2, new Vec2(224f, 190f));
            var hero = sim.Spawn(0, start, 1000f, 450f);

            Assert.IsTrue(sim.Apply(hero, Order.Move(goal)));
            int maxTicks = TestTime.Ticks(10.0);
            for (int i = 0; i < maxTicks && hero.MoveTarget.HasValue; i++)
            {
                sim.Step();
                Assert.IsTrue(nav.IsWalkablePoint(hero.Position.X, hero.Position.Y));
            }
            Assert.IsNull(hero.MoveTarget);
            Assert.LessOrEqual(Vec2.Distance(hero.Position, goal), 2f);
        }

        [Test]
        public void FuyukiZenitsuComboGQ_NeverSticksOutsideMainComponent()
        {
            var nav = fuyukiNav;
            var spawn = new Vec2(-5357.255f, 504.23538f);
            ushort mainComp = nav.ComponentId(spawn.X, spawn.Y);
            Assert.AreNotEqual(0, mainComp);

            var probeSim = new Simulation(isAuthority: true, nav: nav);
            probeSim.GetArenaBounds(spawn, out var bMin, out var bMax);
            var bCenter = (bMin + bMax) * 0.5f;
            var bHalf = (bMax - bMin) * 0.5f;
            var angles = new[] { 0f, 35f, 75f, 120f, 165f, 210f, 255f, 310f };
            var aims = new[]
            {
                bCenter,
                bCenter + new Vec2(-bHalf.X * 0.7f, bHalf.Y * 0.7f),
                bCenter + new Vec2(bHalf.X * 0.7f, bHalf.Y * 0.7f),
                bCenter + new Vec2(bHalf.X * 0.7f, -bHalf.Y * 0.7f),
            };
            var pathfinder = new NavPathfinder();
            var pathScratch = new List<Vec2>();

            for (int a = 0; a < angles.Length; a++)
            {
                bool finalDash = (a % 2) == 0;
                var sim = new Simulation(isAuthority: true, nav: nav);
                var zen = sim.Spawn(0, spawn, 100000f, 450f, Loadouts.Zenitsu);
                var combo = ZenitsuCombo.Of(zen);

                Assert.IsTrue(sim.Apply(zen, Order.Cast(9, spawn + new Vec2(500f, 0f))));
                for (int i = TestTime.Ticks(12); i > 0 && combo.Stage != ThunderComboStage.Flight; i--) sim.Step();
                Assert.AreEqual(ThunderComboStage.Flight, combo.Stage);
                Assert.AreEqual(mainComp, nav.ComponentId(zen.Position.X, zen.Position.Y),
                    $"Flight anchor left main component at {zen.Position}.");

                double burn = finalDash ? 28.5 : 26.25;
                for (int i = TestTime.Ticks(burn); i > 0; i--) sim.Step();
                Assert.AreEqual(ThunderComboStage.Flight, combo.Stage);

                var aim = aims[a % aims.Length];
                float rad = angles[a] * (MathF.PI / 180f);
                Assert.IsTrue(sim.Apply(zen, Order.CastLine(0, aim, rad)),
                    $"G-Q order rejected for aim={aim}, deg={angles[a]}.");

                for (int i = TestTime.Ticks(6); i > 0 && combo.Stage != ThunderComboStage.None; i--) sim.Step();
                Assert.AreEqual(ThunderComboStage.None, combo.Stage, $"Combo failed to end for deg={angles[a]}.");
                Assert.IsTrue(nav.IsWalkablePoint(zen.Position.X, zen.Position.Y),
                    $"Landing not walkable at {zen.Position} (deg={angles[a]}, final={finalDash}).");
                Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(zen.Position.X, zen.Position.Y),
                    $"Landing left ZoneArena at {zen.Position} (deg={angles[a]}, final={finalDash}).");
                Assert.AreEqual(mainComp, nav.ComponentId(zen.Position.X, zen.Position.Y),
                    $"Landing trapped on disconnected component at {zen.Position} (deg={angles[a]}, final={finalDash}).");

                pathScratch.Clear();
                Assert.IsTrue(pathfinder.FindPath(nav, zen.Position, spawn, pathScratch, out _),
                    $"No path back to spawn from {zen.Position} (deg={angles[a]}, final={finalDash}).");
            }
        }
    }
}
