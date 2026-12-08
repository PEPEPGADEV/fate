using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Fbt.Core;
using NUnit.Framework;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public partial class MapNavigationTests
    {
        MapNavGrid fuyukiNav;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            TestData.EnsureNpcLoaded();
            fuyukiNav = TestData.FuyukiNav();
        }

        static MapNavGrid BuildGrid(int w, int h, float cell = 64f, float originX = 0f, float originY = 0f,
            Action<byte[], byte[], float[], int, int> configure = null)
        {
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
            return MapNavGrid.Create(w, h, cell, originX, originY, hw, hh, cell * 0.5f, flags, zones, heights);
        }

        static void SetCellHeight(float[] heights, int hw, int col, int row, float z)
        {
            int hc = col * 2, hr = row * 2;
            heights[hr * hw + hc] = z;
            heights[hr * hw + hc + 1] = z;
            heights[(hr + 1) * hw + hc] = z;
            heights[(hr + 1) * hw + hc + 1] = z;
        }

        [Test]
        public void WalksAroundHouseObstacleAndStopsAtBoundary()
        {
            // 9x5 grid, central vertical wall/house at col=4, rows 0..3 (opening only at row=4).
            var nav = BuildGrid(9, 5, configure: (flags, zones, _, _, _) =>
            {
                for (int r = 0; r <= 3; r++) flags[r * 9 + 4] = 0;
                // Tree at (6, 2)
                flags[2 * 9 + 6] = MapNavGrid.NavWalkable | MapNavGrid.NavTree;
            });

            var sim = new Simulation(isAuthority: true, nav: nav);
            var start = nav.CellCenter(1, 1);
            var goal = nav.CellCenter(7, 1);
            var u = sim.Spawn(0, start, 1000f, 400f);

            Assert.IsTrue(sim.Apply(u, Order.Move(goal)));
            Assert.Greater(u.MoveWaypoints.Count, 0, "Expected smoothed A* waypoints around obstacle.");

            for (int i = 0; i < 300 && u.MoveTarget.HasValue; i++)
            {
                sim.Step();
                Assert.IsTrue(nav.IsWalkablePoint(u.Position.X, u.Position.Y), $"Unit entered blocked ground at {u.Position}");
                Assert.IsFalse(nav.HasTree(u.Position.X, u.Position.Y), $"Unit entered tree cell at {u.Position}");
            }
            Assert.IsNull(u.MoveTarget);
            Assert.LessOrEqual(Vec2.Distance(u.Position, goal), 1f);

            // Clicking far outside the grid walks cleanly up to the clamped arena boundary.
            Assert.IsTrue(sim.Apply(u, Order.Move(new Vec2(5000f, 5000f))));
            for (int i = 0; i < 180 && u.MoveTarget.HasValue; i++)
            {
                sim.Step();
                Assert.IsTrue(nav.IsWalkablePoint(u.Position.X, u.Position.Y));
            }
            Assert.IsNull(u.MoveTarget);
            Assert.Greater(u.Position.X, nav.Cell * 8f);
            Assert.LessOrEqual(u.Position.X, nav.Cell * 9f - nav.WallMargin + 0.05f);
        }

        [Test]
        public void NearestFreeStaysInsideOwnZoneAcrossBlockedSea()
        {
            // Arena island on cols 0..3, blocked sea cols 4..7, AOTK island cols 8..11.
            var nav = BuildGrid(12, 3, configure: (flags, zones, _, _, _) =>
            {
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 4; c <= 7; c++) { flags[r * 12 + c] = 0; zones[r * 12 + c] = MapNavGrid.ZoneOutside; }
                    for (int c = 8; c < 12; c++) zones[r * 12 + c] = MapNavGrid.ZoneAotk;
                }
            });

            var sim = new Simulation(isAuthority: true, nav: nav);
            var u = sim.Spawn(0, nav.CellCenter(1, 1), 1000f, 400f);

            // Click directly onto the distant AOTK plateau across the sea: unit stays in ZoneArena.
            Assert.IsTrue(sim.Apply(u, Order.Move(nav.CellCenter(10, 1))));
            for (int i = 0; i < 180 && u.MoveTarget.HasValue; i++) sim.Step();

            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(u.Position.X, u.Position.Y));
            Assert.Less(u.Position.X, 4f * nav.Cell);
        }

        [Test]
        public void CliffBlocksDirectPathDashesAndKnockbacksWhileStairsConnect()
        {
            // 7x5 grid: left plateau col 0..2 at z=0, right plateau col 4..6 at z=128.
            // Col 3 rows 0..3 are z=128 (creating a 128u cliff between col 2 and col 3!).
            // Col 3 row 4 has stair step z=64 (creating a ramp <= 64u wait: let's do col 2..4 via stairs at row 4: z=0 -> z=40 -> z=84 -> z=128).
            var nav = BuildGrid(8, 5, configure: (_, _, heights, hw, _) =>
            {
                for (int r = 0; r < 5; r++)
                {
                    for (int c = 0; c <= 2; c++) SetCellHeight(heights, hw, c, r, 0f);
                    for (int c = 3; c < 8; c++) SetCellHeight(heights, hw, c, r, 128f);
                }
                // Build a gentle stair along row 4 across cols 2..5: 0, 32, 64, 96, 128
                SetCellHeight(heights, hw, 2, 4, 0f);
                SetCellHeight(heights, hw, 3, 4, 32f);
                SetCellHeight(heights, hw, 4, 4, 64f);
                SetCellHeight(heights, hw, 5, 4, 96f);
                SetCellHeight(heights, hw, 6, 4, 128f);
            });

            var start = nav.CellCenter(1, 1);
            var cliffGoal = nav.CellCenter(4, 1);
            Assert.IsFalse(nav.LineFree(start, cliffGoal), "128u cliff between col 2 and col 3 must block LineFree.");

            // Walking routes via stairs at row 4 without ever jumping the cliff.
            var sim = new Simulation(isAuthority: true, nav: nav);
            var walker = sim.Spawn(0, start, 1000f, 450f);
            Assert.IsTrue(sim.Apply(walker, Order.Move(cliffGoal)));
            float prevH = nav.GroundHeight(walker.Position.X, walker.Position.Y);
            for (int i = 0; i < 400 && walker.MoveTarget.HasValue; i++)
            {
                sim.Step();
                float h = nav.GroundHeight(walker.Position.X, walker.Position.Y);
                Assert.LessOrEqual(MathF.Abs(h - prevH), MapNavGrid.MaxStepHeight + 1f);
                prevH = h;
            }
            Assert.IsNull(walker.MoveTarget);
            Assert.LessOrEqual(Vec2.Distance(walker.Position, cliffGoal), 1f);
            Assert.AreEqual(128f, nav.GroundHeight(walker.Position.X, walker.Position.Y), 2f);

            // Ground dash toward the cliff stops before col 3 and finishes cleanly as Completed (for W strike / D finisher).
            var dasher = sim.Spawn(0, nav.CellCenter(2, 1), 1000f, 300f, Loadouts.Ikki);
            var ikkiW = (IkkiW)dasher.Abilities[1];
            Assert.IsTrue(sim.Apply(dasher, Order.Cast(1, cliffGoal)));
            for (int i = 0; i < 90; i++) sim.Step();
            Assert.AreEqual(DashEnd.Completed, dasher.LastDashEnd);
            Assert.Less(dasher.Position.X, 3f * nav.Cell, "Dash must stop on low plateau before 128u cliff.");
            Assert.AreEqual(0f, nav.GroundHeight(dasher.Position.X, dasher.Position.Y), 5f);

            // Knockback into the cliff stops at the cliff edge instead of throwing onto high ground.
            var kbTarget = sim.Spawn(1, nav.CellCenter(2, 2), 1000f, 300f);
            sim.ApplyKnockback(kbTarget, dasher, Vec2.UnitX, 500f, 0.25f);
            for (int i = 0; i < 30; i++) sim.Step();
            Assert.Less(kbTarget.Position.X, 3f * nav.Cell);
            Assert.AreEqual(0f, nav.GroundHeight(kbTarget.Position.X, kbTarget.Position.Y), 5f);
        }

        [Test]
        public void BlinksCrossCliffsAndClampOutOfBlockedWalls()
        {
            var nav = BuildGrid(7, 5, configure: (flags, _, heights, hw, _) =>
            {
                for (int r = 0; r < 5; r++)
                {
                    for (int c = 0; c <= 2; c++) SetCellHeight(heights, hw, c, r, 0f);
                    for (int c = 3; c <= 6; c++) SetCellHeight(heights, hw, c, r, 128f);
                }
                // House block on col 5, row 2
                flags[2 * 7 + 5] = 0;
            });

            var sim = new Simulation(isAuthority: true, nav: nav);
            var ikki = sim.Spawn(0, nav.CellCenter(2, 2), 1000f, 300f, Loadouts.Ikki);
            var dummy = sim.Spawn(1, nav.CellCenter(4, 2) + new Vec2(0f, 90f), 1000f, 300f);

            // Activate Combat Boost (F = slot 4) and blink across the 128u cliff onto the high plateau.
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vec2.Zero)));
            for (int i = 0; i < 100; i++) sim.Step();

            var plateau = nav.CellCenter(4, 2);
            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(plateau)));
            Assert.AreEqual(plateau, ikki.Position);
            Assert.AreEqual(128f, nav.GroundHeight(ikki.Position.X, ikki.Position.Y), 1f);

            // Hit the enemy with Q to reset blink cooldown, then blink into the blocked house at (5, 2).
            Simulation.Face(ikki, dummy.Position - ikki.Position, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, dummy.Position)));
            for (int i = 0; i < 30; i++) sim.Step();

            Assert.IsTrue(sim.Apply(ikki, Order.AttackMove(nav.CellCenter(5, 2))));
            Assert.IsTrue(nav.IsWalkablePoint(ikki.Position.X, ikki.Position.Y));
            Assert.AreEqual(128f, nav.GroundHeight(ikki.Position.X, ikki.Position.Y), 1f);

            // Also verify IkkiE marker + IkkiEE recast clamps outside blocked walls.
            var houseCenter = nav.CellCenter(5, 2);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, houseCenter)));
            while (Vec2.Distance(ikki.Position, houseCenter) > 40f && sim.ProjectileOf(ikki, ikki.Abilities[2]) is Projectile marker)
            {
                if (Vec2.Distance(marker.Position, houseCenter) < 40f) break;
                sim.Step();
            }
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(2, Vec2.Zero)));
            Assert.IsTrue(nav.IsWalkablePoint(ikki.Position.X, ikki.Position.Y));
            Assert.AreEqual(128f, nav.GroundHeight(ikki.Position.X, ikki.Position.Y), 1f);
        }

        [Test]
        public void WaypointSnapshotRoundTripAndPredictionMatchServer()
        {
            var nav = BuildGrid(9, 5, configure: (flags, _, _, _, _) =>
            {
                for (int r = 0; r <= 3; r++) flags[r * 9 + 4] = 0;
            });

            var server = new Simulation(isAuthority: true, nav: nav);
            var sUnit = server.Spawn(0, nav.CellCenter(1, 1), 1000f, 350f, Loadouts.Ikki);
            var prediction = new ClientPrediction(nav);

            // Initial snapshot to establish unit 0 on client
            byte[] snap0;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                server.WriteState(w);
                snap0 = ms.ToArray();
            }
            Assert.IsTrue(prediction.OnSnapshot(snap0, 0, 0, 0.0));

            // Send buffered move order around the obstacle on both client and server
            var goal = nav.CellCenter(7, 1);
            var frame = prediction.Tick(Order.Move(goal));
            var q = new ServerInputQueue();
            q.Enqueue(frame);
            q.ApplyTick(server, sUnit);
            server.Step();

            for (int t = 0; t < 20; t++)
            {
                var idle = prediction.Tick(default);
                q.Enqueue(idle);
                q.ApplyTick(server, sUnit);
                server.Step();
            }

            // Round-trip mid-path server snapshot & compare client predicted position to server
            byte[] snapMid;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                server.WriteState(w, includeHistory: false);
                snapMid = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false, nav: nav);
            using (var r = new BinaryReader(new MemoryStream(snapMid)))
                mirror.ReadState(r);

            var mUnit = mirror.GetUnit(0);
            Assert.AreEqual(sUnit.Position, mUnit.Position);
            Assert.AreEqual(sUnit.MoveTarget, mUnit.MoveTarget);
            Assert.AreEqual(sUnit.MoveWaypoints.Count, mUnit.MoveWaypoints.Count);
            for (int i = 0; i < sUnit.MoveWaypoints.Count; i++)
                Assert.AreEqual(sUnit.MoveWaypoints[i], mUnit.MoveWaypoints[i]);

            // Deliver mid-path server snapshot to ClientPrediction and advance RemoteInterpolation to server tick.
            Assert.IsTrue(prediction.OnSnapshot(snapMid, q.LastApplied, 0, 21 * (double)Simulation.TickDt));
            prediction.Remote.Advance(2.0);
            Assert.LessOrEqual(Vec2.Distance(prediction.OwnUnit.Position, sUnit.Position), 1e-3f);
        }

        [Test]
        public void RealFuyukiNavRoutesAcrossMapWithoutEnteringObstaclesOrJumpingCliffs()
        {
            var nav = fuyukiNav;

            var leftSpawn = new Vec2(-5357.255f, 504.23538f);
            var rightSpawn = new Vec2(7295.885f, 4160.0347f);

            var sim = new Simulation(isAuthority: true, nav: nav);
            var hero = sim.Spawn(0, nav.NearestFree(leftSpawn, MapNavGrid.ZoneArena), 1000f, 650f);
            Assert.IsTrue(sim.Apply(hero, Order.Move(rightSpawn)));
            Assert.IsTrue(hero.MoveTarget.HasValue);

            float prevH = nav.GroundHeight(hero.Position.X, hero.Position.Y);
            for (int i = 0; i < 4000 && hero.MoveTarget.HasValue; i++)
            {
                sim.Step();
                if (!nav.IsTraversable(hero.Position.X, hero.Position.Y))
                    Assert.Fail($"Step {i}: non-traversable at {hero.Position}");
                if (nav.ZoneId(hero.Position.X, hero.Position.Y) != MapNavGrid.ZoneArena)
                    Assert.Fail($"Step {i}: left ZoneArena at {hero.Position}");
                float h = nav.GroundHeight(hero.Position.X, hero.Position.Y);
                if (MathF.Abs(h - prevH) > MapNavGrid.MaxStepHeight)
                    Assert.Fail($"Step {i}: cliff jump {prevH} -> {h} at {hero.Position}");
                prevH = h;
            }

            Assert.IsNull(hero.MoveTarget, "Hero did not finish walking from Left Spawn to Right Spawn.");
            Assert.LessOrEqual(Vec2.Distance(hero.Position, nav.NearestFree(rightSpawn, MapNavGrid.ZoneArena)), 2f);
        }

        [Test]
        public void UnreachableClicksAndIsolatedPocketsResolveInMicrosecondsOnFuyuki()
        {
            var nav = fuyukiNav;

            var leftSpawn = new Vec2(-5357.255f, 504.23538f);
            ushort heroComp = nav.ComponentId(leftSpawn.X, leftSpawn.Y);
            Assert.AreNotEqual(0, heroComp);

            var targets = new List<Vec2>
            {
                new Vec2(-25000f, -15000f), // far sea / out-of-bounds
                new Vec2(20000f, 18000f),   // deep mountains / out-of-bounds
                new Vec2(-500f, -4500f),    // separate ZoneAotk island
            };

            // Locate an isolated walkable ZoneArena pocket disconnected from the main arena component.
            for (int r = 0; r < nav.Height; r++)
            {
                for (int c = 0; c < nav.Width; c++)
                {
                    if (!nav.IsCellTraversable(c, r)) continue;
                    var center = nav.CellCenter(c, r);
                    if (nav.ZoneId(center.X, center.Y) == MapNavGrid.ZoneArena && nav.ComponentId(center.X, center.Y) != heroComp)
                    {
                        targets.Add(center);
                        goto FoundPocket;
                    }
                }
            }
        FoundPocket:
            Assert.GreaterOrEqual(targets.Count, 4, "Expected at least one isolated ZoneArena pocket in fuyuki.nav.");

            var sim = new Simulation(isAuthority: true, nav: nav);
            var hero = sim.Spawn(0, nav.NearestFreeInComponent(leftSpawn, heroComp, MapNavGrid.ZoneArena), 1000f, 350f);

            // Warmup JIT & buffers
            sim.Apply(hero, Order.Move(targets[0]));

            // Part A: 200 consecutive held/dragged RMB ticks across unreachable regions (with slight cursor drift).
            var swHeld = Stopwatch.StartNew();
            for (int t = 0; t < targets.Count; t++)
            {
                var baseTarget = targets[t];
                for (int rep = 0; rep < 50; rep++)
                {
                    var pt = baseTarget + new Vec2(rep * 2f, -rep * 2f);
                    Assert.IsTrue(sim.Apply(hero, Order.Move(pt)));
                    Assert.IsTrue(hero.MoveTarget.HasValue);
                    var goal = hero.MoveWaypoints.Count > 0 ? hero.MoveWaypoints[hero.MoveWaypoints.Count - 1] : hero.MoveTarget.Value;
                    Assert.AreEqual(heroComp, nav.ComponentId(goal.X, goal.Y), $"Goal escaped hero component for target #{t}");
                }
            }
            swHeld.Stop();
            Assert.Less(swHeld.Elapsed.TotalMilliseconds, 35.0, $"200 held-RMB unreachable Order.Move calls took {swHeld.Elapsed.TotalMilliseconds:F2} ms");

            // Part B: 50 worst-case alternating cross-map unreachable jumps (forcing fresh A* each call).
            var swJump = Stopwatch.StartNew();
            for (int i = 0; i < 50; i++)
            {
                Assert.IsTrue(sim.Apply(hero, Order.Move(targets[i % targets.Count])));
                Assert.IsTrue(hero.MoveTarget.HasValue);
                var goal = hero.MoveWaypoints.Count > 0 ? hero.MoveWaypoints[hero.MoveWaypoints.Count - 1] : hero.MoveTarget.Value;
                Assert.AreEqual(heroComp, nav.ComponentId(goal.X, goal.Y));
            }
            swJump.Stop();
            Assert.Less(swJump.Elapsed.TotalMilliseconds, 120.0, $"50 cross-map unreachable Order.Move jumps took {swJump.Elapsed.TotalMilliseconds:F2} ms");
        }

        [Test]
        public void OffMapClicksMoveInClickDirectionWithoutDetouring()
        {
            // 10x7 grid: protruding wings at rows 0 and 6 (cols 6..9), recessed bay on rows 1..5 (cols 6..9 exterior).
            // Interior tree at (2, 3) between hero and west edge; cliff at row 5 (cols 0..4 at z=0, row 6 at z=128)
            // with distant stairs only at col 9.
            var nav = BuildGrid(10, 7, configure: (flags, zones, heights, hw, _) =>
            {
                for (int r = 1; r <= 5; r++)
                {
                    for (int c = 6; c <= 9; c++)
                    {
                        flags[r * 10 + c] = 0;
                        zones[r * 10 + c] = MapNavGrid.ZoneOutside;
                    }
                }
                // Interior tree at (2, 3)
                flags[3 * 10 + 2] = MapNavGrid.NavWalkable | MapNavGrid.NavTree;
                // High ground strip along row 6 (cols 0..9) connected only via stairs at col 9? Wait: col 9 rows 1..5 are exterior,
                // so put stairs at col 5, row 5..6? Wait: hero is at (1, 5) clicking North; let's connect row 6 via stairs at col 5 (x=5)
                // wait: from (1,5) to (1,6) via (5,5) is 4+1+4=9 cells vs direct 1 cell -> >1.5x+4? 9 <= 1.5+4=5.5 -> true, >5.5!
                for (int c = 0; c <= 9; c++) SetCellHeight(heights, hw, c, 6, 128f);
                SetCellHeight(heights, hw, 5, 5, 40f);
                SetCellHeight(heights, hw, 5, 6, 84f);
            });

            var sim = new Simulation(isAuthority: true, nav: nav);

            // 1. Recessed bay: hero at (5, 3) clicks straight East off-map -> does not detour to wings at row 0 or 6.
            var bayHero = sim.Spawn(0, nav.CellCenter(5, 3), 1000f, 400f);
            Assert.IsTrue(sim.Apply(bayHero, Order.Move(new Vec2(5000f, nav.CellCenter(5, 3).Y))));
            for (int i = 0; i < 60 && bayHero.MoveTarget.HasValue; i++) sim.Step();
            Assert.Less(Vec2.Distance(bayHero.Position, nav.CellCenter(5, 3)), nav.Cell);

            // 2. Diagonal off-map click from (3, 1) toward (1200, -500) -> moves toward south edge intersection, not SE corner.
            var diagHero = sim.Spawn(0, nav.CellCenter(3, 1), 1000f, 400f);
            var diagStart = diagHero.Position;
            var diagGoal = new Vec2(1200f, -500f);
            Assert.IsTrue(sim.Apply(diagHero, Order.Move(diagGoal)));
            for (int i = 0; i < 120 && diagHero.MoveTarget.HasValue; i++) sim.Step();
            Assert.Less(diagHero.Position.Y, nav.Cell * 0.5f);
            float tSouth = (0f - diagStart.Y) / (diagGoal.Y - diagStart.Y);
            float expectedX = diagStart.X + (diagGoal.X - diagStart.X) * tSouth;
            Assert.Less(MathF.Abs(diagHero.Position.X - expectedX), nav.Cell);

            // 3. Interior tree between (3, 3) and west edge: clicking far West routes around tree to west edge at row 3.
            var treeHero = sim.Spawn(0, nav.CellCenter(3, 3), 1000f, 400f);
            Assert.IsTrue(sim.Apply(treeHero, Order.Move(new Vec2(-2000f, nav.CellCenter(3, 3).Y))));
            for (int i = 0; i < 120 && treeHero.MoveTarget.HasValue; i++)
            {
                sim.Step();
                Assert.IsTrue(nav.IsWalkablePoint(treeHero.Position.X, treeHero.Position.Y));
            }
            Assert.Less(treeHero.Position.X, nav.Cell * 0.5f);
            Assert.Less(MathF.Abs(treeHero.Position.Y - nav.CellCenter(3, 3).Y), nav.Cell);

            // 4. Cliff near north edge at (1, 5): clicking straight North off-map stops at cliff instead of detouring via col 5 stairs.
            var cliffHero = sim.Spawn(0, nav.CellCenter(1, 5), 1000f, 400f);
            sim.Apply(cliffHero, Order.Move(new Vec2(nav.CellCenter(1, 5).X, 5000f)));
            for (int i = 0; i < 120 && cliffHero.MoveTarget.HasValue; i++) sim.Step();
            Assert.Less(cliffHero.Position.Y, nav.Cell * 6f);
            Assert.Less(MathF.Abs(cliffHero.Position.X - nav.CellCenter(1, 5).X), nav.Cell);
        }

        [Test]
        public void FuyukiOffMapClicksWalkTowardEdgeWithoutDetouring()
        {
            var nav = fuyukiNav;

            var sim = new Simulation(isAuthority: true, nav: nav);

            // 1. Right Spawn clicking East off-map: walks straight East toward edge without detouring NE to (7968, 4704).
            var rightSpawn = new Vec2(7295.885f, 4160.0347f);
            var h1 = sim.Spawn(0, nav.NearestFree(rightSpawn, MapNavGrid.ZoneArena), 1000f, 650f);
            Assert.IsTrue(sim.Apply(h1, Order.Move(new Vec2(9500f, 4160.0347f))));
            for (int i = 0; i < 180 && h1.MoveTarget.HasValue; i++) sim.Step();
            Assert.Greater(h1.Position.X, rightSpawn.X + 200f);
            Assert.Less(MathF.Abs(h1.Position.Y - rightSpawn.Y), 80f);

            // 2. NW recessed edge clicking North off-map: stays near edge instead of detouring 1500u east.
            var nwEdge = nav.NearestFree(new Vec2(-7968f, 7216f), MapNavGrid.ZoneArena);
            var h2 = sim.Spawn(0, nwEdge, 1000f, 650f);
            sim.Apply(h2, Order.Move(new Vec2(-7968f, 7612f)));
            for (int i = 0; i < 120 && h2.MoveTarget.HasValue; i++) sim.Step();
            Assert.Less(Vec2.Distance(h2.Position, nwEdge), 128f);

            // 3. SE harbor edge clicking South off-map: stays north of y=350 instead of detouring across the bay.
            var seEdge = nav.NearestFree(new Vec2(7648f, 608f), MapNavGrid.ZoneArena);
            var h3 = sim.Spawn(0, seEdge, 1000f, 650f);
            sim.Apply(h3, Order.Move(new Vec2(7648f, -892f)));
            for (int i = 0; i < 120 && h3.MoveTarget.HasValue; i++) sim.Step();
            Assert.Greater(h3.Position.Y, 350f);

            // 4. North cliff at (-352, 6624) clicking North off-map: stops straight at cliff without generating a cross-map path.
            var northCliff = nav.NearestFree(new Vec2(-352f, 6624f), MapNavGrid.ZoneArena);
            var h4 = sim.Spawn(0, northCliff, 1000f, 650f);
            sim.Apply(h4, Order.Move(new Vec2(-352f, 8000f)));
            Assert.AreEqual(0, h4.MoveWaypoints.Count);
            for (int i = 0; i < 120 && h4.MoveTarget.HasValue; i++) sim.Step();
            Assert.Less(MathF.Abs(h4.Position.X - northCliff.X), 80f);
        }

        [Test]
        public void FuyukiBareGrassSlopesAreBlockedAndRouteViaStairs()
        {
            var nav = fuyukiNav;

            // Stair_08a_SouthRiverWestSouth is passable, while flanking retaining walls/railings are blocked.
            Assert.IsTrue(nav.LineFree(new Vec2(-820f, -568f), new Vec2(-280f, -568f)), "Stair_08a must be passable.");
            Assert.IsFalse(nav.LineFree(new Vec2(-560f, -920f), new Vec2(-280f, -920f)), "South flanking embankment/wall must block.");
            Assert.IsFalse(nav.LineFree(new Vec2(-560f, -200f), new Vec2(-280f, -200f)), "North flanking embankment/wall must block.");

            // Walking between the flanking sides crosses the plateau step strictly via Stair_08a.
            var sim = new Simulation(isAuthority: true, nav: nav);
            var start = new Vec2(-560f, -920f);
            var goal = new Vec2(-280f, -920f);
            var hero = sim.Spawn(0, start, 1000f, 650f);
            Assert.IsTrue(sim.Apply(hero, Order.Move(goal)));
            Assert.IsTrue(hero.MoveTarget.HasValue);

            float prevH = nav.GroundHeight(hero.Position.X, hero.Position.Y);
            bool crossedViaStair = false;
            for (int i = 0; i < 600 && hero.MoveTarget.HasValue; i++)
            {
                sim.Step();
                float h = nav.GroundHeight(hero.Position.X, hero.Position.Y);
                Assert.LessOrEqual(MathF.Abs(h - prevH), MapNavGrid.MaxStepHeight + 1f);
                if (hero.Position.Y >= -760f && hero.Position.Y <= -380f && h > 140f && h < 240f)
                    crossedViaStair = true;
                prevH = h;
            }
            Assert.IsNull(hero.MoveTarget);
            Assert.LessOrEqual(Vec2.Distance(hero.Position, goal), 2f);
            Assert.IsTrue(crossedViaStair, "Route must descend via Stair_08a rather than the embankment.");

            // Stair_09_SouthRiverEastSouth is passable, while its south flank is blocked.
            Assert.IsTrue(nav.LineFree(new Vec2(1620f, -568f), new Vec2(2150f, -568f)), "Stair_09 must be passable.");
            Assert.IsFalse(nav.LineFree(new Vec2(1620f, -920f), new Vec2(1880f, -920f)), "Stair_09 south flank must block.");

            // Previously blocked stairways & Ryuudou Temple share the main arena connected component.
            var leftSpawn = new Vec2(-5357.255f, 504.23538f);
            ushort mainComp = nav.ComponentId(leftSpawn.X, leftSpawn.Y);
            Assert.AreNotEqual(0, mainComp);

            Assert.IsTrue(nav.LineFree(new Vec2(100f, 5024f), new Vec2(-540f, 5024f)), "ParkBridgeWest native stair must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(-1632f, 7040f), new Vec2(-1632f, 6300f)), "ParkNorth native stair must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(-6040f, 2320f), new Vec2(-6040f, 1880f)), "Stair_10_SchoolBack must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(-6950f, 984f), new Vec2(-6500f, 984f)), "Stair_13_SchoolWestPark must be passable.");
            Assert.IsTrue(nav.LineFree(new Vec2(-6360f, 100f), new Vec2(-6360f, 1500f)), "Back-of-School platform must be passable.");

            Assert.AreEqual(mainComp, nav.ComponentId(-1550f, 7050f), "Park North must connect to main arena.");
            Assert.AreEqual(mainComp, nav.ComponentId(-7700f, 2400f), "Ryuudou Temple top must connect to main arena.");
            Assert.AreEqual(mainComp, nav.ComponentId(-6200f, 2408f), "Ryuudou East stair foot must connect to main arena.");
            Assert.IsTrue(nav.LineFree(new Vec2(-6260f, 2408f), new Vec2(-7400f, 2408f)), "Ryuudou East Grand Staircase must be passable.");
            Assert.IsFalse(nav.LineFree(new Vec2(-6600f, 1950f), new Vec2(-7000f, 1950f)), "Ryuudou East Stair south flank must block.");
            Assert.IsFalse(nav.LineFree(new Vec2(-6600f, 2850f), new Vec2(-7000f, 2850f)), "Ryuudou East Stair north flank must block.");
            Assert.IsTrue(nav.LineFree(new Vec2(-7736f, 3300f), new Vec2(-7736f, 4480f)), "Ryuudou North Exit Staircase must be passable.");
            Assert.IsFalse(nav.LineFree(new Vec2(-8050f, 3300f), new Vec2(-8050f, 4050f)), "Ryuudou North Stair west cliff must block.");
            Assert.IsTrue(nav.LineFree(new Vec2(-7320f, 4480f), new Vec2(-7320f, 5040f)), "Stair_16_NWEmiyaGrove must be passable.");
            Assert.IsFalse(nav.LineFree(new Vec2(-7680f, 4650f), new Vec2(-7680f, 4950f)), "West Emiya Grove retaining wall must block.");

            var start2 = new Vec2(-7736f, 4480f);
            var goal2 = new Vec2(-6400f, 5740f);
            var hero2 = sim.Spawn(0, start2, 1000f, 650f);
            Assert.IsTrue(sim.Apply(hero2, Order.Move(goal2)));
            bool crossedStair16 = false;
            for (int i = 0; i < 600 && hero2.MoveTarget.HasValue; i++)
            {
                sim.Step();
                float h = nav.GroundHeight(hero2.Position.X, hero2.Position.Y);
                if (hero2.Position.X >= -7430f && hero2.Position.X <= -7210f && h > 280f && h < 490f)
                    crossedStair16 = true;
            }
            Assert.IsTrue(crossedStair16, "Route from Ryuudou North Exit must climb Stair_16_NWEmiyaGrove.");
            Assert.LessOrEqual(Vec2.Distance(hero2.Position, goal2), 8f, "Must reach NW Mansion Forecourt from Ryuudou North Exit via Stair_16.");

            // Ryuudou South Exit Staircase (Stair_17a/b), South Forecourt & Sakura Castle Alley
            Assert.IsTrue(nav.LineFree(new Vec2(-7736f, 1620f), new Vec2(-7736f, 460f)), "Ryuudou South Exit Staircase must be passable.");
            Assert.IsFalse(nav.LineFree(new Vec2(-8050f, 1400f), new Vec2(-8050f, 1050f)), "Ryuudou South Bastion west cliff must block.");
            Assert.IsFalse(nav.LineFree(new Vec2(-7350f, 1400f), new Vec2(-7350f, 1050f)), "Ryuudou South Bastion east cliff must block.");

            var castleGoal = new Vec2(-8060f, -660f);
            Assert.IsTrue(nav.LineFree(new Vec2(-6520f, -720f), castleGoal), "Main Sakura Castle Alley must be unobstructed to the castle road threshold.");
            var alleyHero = sim.Spawn(0, new Vec2(-6520f, -720f), 1000f, 650f);
            Assert.IsTrue(sim.Apply(alleyHero, Order.Move(castleGoal)));
            for (int i = 0; i < 600 && alleyHero.MoveTarget.HasValue; i++)
            {
                sim.Step();
                Assert.IsTrue(nav.IsTraversable(alleyHero.Position.X, alleyHero.Position.Y));
            }
            Assert.LessOrEqual(Vec2.Distance(alleyHero.Position, castleGoal), 8f, "Must walk smoothly down Main Sakura Castle Alley.");

            var southSim = new Simulation(isAuthority: true, nav: nav);
            var templeSouthHero = southSim.Spawn(0, new Vec2(-7736f, 1750f), 1000f, 650f);
            Assert.IsTrue(southSim.Apply(templeSouthHero, Order.Move(castleGoal)));
            float prevSouthH = nav.GroundHeight(templeSouthHero.Position.X, templeSouthHero.Position.Y);
            bool crossedSouthStair = false;
            for (int i = 0; i < 900 && templeSouthHero.MoveTarget.HasValue; i++)
            {
                southSim.Step();
                Assert.IsTrue(nav.IsTraversable(templeSouthHero.Position.X, templeSouthHero.Position.Y));
                float h = nav.GroundHeight(templeSouthHero.Position.X, templeSouthHero.Position.Y);
                Assert.LessOrEqual(MathF.Abs(h - prevSouthH), MapNavGrid.MaxStepHeight + 1f);
                if (templeSouthHero.Position.X >= -7920f && templeSouthHero.Position.X <= -7550f && h > 300f && h < 740f)
                    crossedSouthStair = true;
                prevSouthH = h;
            }
            Assert.IsTrue(crossedSouthStair, "Route from Ryuudou South Gate to Castle Road must descend Stair_17a/b.");
            Assert.LessOrEqual(Vec2.Distance(templeSouthHero.Position, castleGoal), 8f, "Must reach Castle Road Threshold from Ryuudou South Gate.");
        }

        [Test]
        public void ZenitsuLightningDashesPassThroughBuildingsAndSettleOutOfBlockedCells()
        {
            // 20x5 grid (1280x320u): building wall on cols 4..6 (rows 0..3) and wide block on cols 14..17 (rows 0..3), leaving row 4 connected.
            var nav = BuildGrid(20, 5, configure: (flags, _, _, _, _) =>
            {
                for (int r = 0; r < 4; r++)
                {
                    for (int c = 4; c <= 6; c++) flags[r * 20 + c] = 0;
                    for (int c = 14; c <= 17; c++) flags[r * 20 + c] = 0;
                }
            });

            var sim = new Simulation(isAuthority: true, nav: nav);
            var zen = sim.Spawn(0, nav.CellCenter(2, 2), 1000f, 300f, Loadouts.Zenitsu);
            sim.AddTalentCurrency(zen, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.LightningForm));
            var q = (ZenitsuQ)zen.Abilities[0];
            float startX = zen.Position.X;

            // Charge Q to full toward +X: passes straight through the cols 4..6 building and completes on the far side.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vec2(startX + 1000f, zen.Position.Y))));
            int chargeTicks = (int)MathF.Ceiling(q.CastTime * Simulation.TickRate) + 2;
            for (int i = 0; i < chargeTicks + 60 && (zen.Casting != null || zen.Dash != null); i++) sim.Step();

            Assert.AreEqual(DashEnd.Completed, zen.LastDashEnd);
            Assert.Greater(zen.Position.X, 7f * nav.Cell, "Zenitsu Q must pass through the building to the far side.");
            Assert.IsTrue(nav.IsWalkablePoint(zen.Position.X, zen.Position.Y));

            // Full-charge Q whose destination lands inside the wide cols 14..17 building settles onto nearest free cell.
            var zen2 = sim.Spawn(0, new Vec2(1024f - q.Distance, nav.CellCenter(0, 2).Y), 1000f, 300f, Loadouts.Zenitsu);
            sim.AddTalentCurrency(zen2, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zen2, ZenitsuTalents.LightningForm));
            Assert.IsTrue(sim.Apply(zen2, Order.Cast(0, new Vec2(zen2.Position.X + 1000f, zen2.Position.Y))));
            for (int i = 0; i < chargeTicks + 60 && (zen2.Casting != null || zen2.Dash != null); i++) sim.Step();

            Assert.AreEqual(DashEnd.Completed, zen2.LastDashEnd);
            Assert.IsTrue(nav.IsWalkablePoint(zen2.Position.X, zen2.Position.Y), "Ending inside a building must settle onto walkable ground.");
        }

        [Test]
        public void LenCatDashSlidesAlongWallsAndClonesFollowSlidPath()
        {
            // 14x16 grid: vertical building wall blocking cols 8..13 (x >= 512).
            var nav = BuildGrid(14, 16, configure: (flags, _, _, _, _) =>
            {
                for (int r = 0; r < 16; r++)
                    for (int c = 8; c < 14; c++)
                        flags[r * 14 + c] = 0;
            });

            var sim = new Simulation(isAuthority: true, nav: nav);
            var hero = sim.Spawn(0, nav.CellCenter(2, 2), 1000f, 300f, Loadouts.Ikki);
            hero.BaseAgility = 60f;
            var len = sim.SpawnMaster(hero, Loadouts.Len);
            len.MasterUpgraded = true;
            var enemy = sim.Spawn(1, nav.CellCenter(6, 3), 4000f, 300f);

            // Summon Len's cat (200u ahead at x=360, y=160) and aim angled (+X, +Y) into the vertical wall at x=512.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(4, Vec2.Zero).WithMaster()));

            var aim = len.Position + new Vec2(400f, 400f);
            Assert.IsTrue(sim.Apply(hero, Order.AttackMove(aim).WithMaster()));

            var lcd = LenCatDash.Of(len);
            // Step through cat pounce -> hit enemy -> 0.5s pause -> carry dash sliding along wall + clones!
            float startY = len.Position.Y;
            bool slidDuringCarry = false;
            bool lifted = false;
            Vec2 trap2 = default, trap3 = default;
            for (int i = 0; i < 160; i++)
            {
                sim.Step();
                if (len.MasterState == MasterState.Active)
                    Assert.Less(len.Position.X, 8f * nav.Cell, "Len must not pass into the building.");
                if (lcd.Stage == LenDashStage.CarryDash && len.Position.Y > startY + 120f)
                    slidDuringCarry = true;
                if (lcd.FirstTrapLifted)
                {
                    lifted = true;
                    trap2 = lcd.Trap2Position;
                    trap3 = lcd.Trap3Position;
                }
            }

            Assert.IsTrue(slidDuringCarry, "CarryDash must keep sliding along the wall instead of stopping.");
            Assert.IsTrue(lifted, "First clone trap must lift the victim.");
            Assert.IsTrue(nav.IsWalkablePoint(trap2.X, trap2.Y), "Clone 2 must follow Len's slid path outside the building.");
            Assert.IsTrue(nav.IsWalkablePoint(trap3.X, trap3.Y), "Clone 3 must follow Len's slid path outside the building.");
            Assert.Less(trap2.X, 8f * nav.Cell);
            Assert.Less(trap3.X, 8f * nav.Cell);
            Assert.Greater(trap3.Y, trap2.Y + 50f, "Clones must advance along the wall slide.");
            Assert.Less(enemy.Position.X, 8f * nav.Cell, "Juggled victim must stay outside the building.");
            Assert.GreaterOrEqual(lcd.TrapHitEvent, 2, "Sliding juggle must carry the victim into follow-up clones along the wall.");
        }

        [Test]
        public void IkkiBookQAndWSlideAlongWallsWithoutEndingEarly()
        {
            // 14x16 grid: vertical wall blocking cols 8..13 (x >= 512).
            var nav = BuildGrid(14, 16, configure: (flags, _, _, _, _) =>
            {
                for (int r = 0; r < 16; r++)
                    for (int c = 8; c < 14; c++)
                        flags[r * 14 + c] = 0;
            });

            var sim = new Simulation(isAuthority: true, nav: nav);
            var startQ = nav.CellCenter(6, 2);
            var ikki = sim.Spawn(0, startQ, 2000f, 300f, Loadouts.Ikki);

            // Open book (R = slot 5), face diagonally (+X, +Y) into the wall at x=512, cast Book Q (slot 0).
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vec2.Zero)));
            Simulation.Face(ikki, new Vec2(1f, 1f), instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vec2.Zero)));

            // Mid-dash after touching the wall, Book Q must still be active and sliding along +Y.
            int activeTicksQ = 0;
            for (int i = 0; i < 60 && ikki.Dash != null; i++)
            {
                sim.Step();
                activeTicksQ++;
                Assert.Less(ikki.Position.X, 8f * nav.Cell, "Book Q must stay outside the wall.");
                Assert.IsTrue(nav.IsWalkablePoint(ikki.Position.X, ikki.Position.Y));
            }
            Assert.AreEqual(DashEnd.Completed, ikki.LastDashEnd);
            Assert.GreaterOrEqual(activeTicksQ, 25, "Book Q must not end early on wall contact.");
            Assert.Greater(ikki.Position.Y, startQ.Y + 250f, "Book Q must slide along the wall.");

            // Book W dashes backward (-Facing): face (-X, -Y) so W goes (+X, +Y) into the wall at x=512.
            var startW = nav.CellCenter(6, 2);
            var ikkiW = sim.Spawn(0, startW, 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(ikkiW, Order.Cast(5, Vec2.Zero)));
            var facingW = Vec2.Normalize(new Vec2(-1f, -1f));
            Simulation.Face(ikkiW, facingW, instant: true);
            Assert.IsTrue(sim.Apply(ikkiW, Order.Cast(1, Vec2.Zero)));

            int activeTicksW = 0;
            for (int i = 0; i < 80 && ikkiW.Dash != null; i++)
            {
                sim.Step();
                activeTicksW++;
                Assert.Less(ikkiW.Position.X, 8f * nav.Cell, "Book W must stay outside the wall.");
                Assert.IsTrue(nav.IsWalkablePoint(ikkiW.Position.X, ikkiW.Position.Y));
            }
            Assert.AreEqual(DashEnd.Completed, ikkiW.LastDashEnd);
            Assert.GreaterOrEqual(activeTicksW, 35, "Book W must not end early on wall contact.");
            Assert.Greater(ikkiW.Position.Y, startW.Y + 250f, "Book W must slide backward along the wall.");
            Assert.Less(Vec2.Distance(ikkiW.Facing, facingW), 1e-3f, "Book W must preserve facing while sliding.");
        }

        [Test]
        public void FuyukiEmiyaGatesAndRyuudouWestWallMatchBakedNav()
        {
            var nav = fuyukiNav;
            var leftSpawn = new Vec2(-5357.255f, 504.23538f);
            ushort mainComp = nav.ComponentId(leftSpawn.X, leftSpawn.Y);
            Assert.AreNotEqual(0, mainComp);

            var eastOutside = new Vec2(-6620f, 6518f);
            var courtyardCenter = new Vec2(-6950f, 6518f);
            var southOutside = new Vec2(-7320f, 5840f);
            var southInside = new Vec2(-7320f, 6220f);

            Assert.IsTrue(nav.LineFree(eastOutside, courtyardCenter), "Emiya East Nagayamon Gate must be passable.");
            Assert.IsTrue(nav.LineFree(southOutside, southInside), "Emiya South Garden Gate must be passable.");
            Assert.AreEqual(mainComp, nav.ComponentId(courtyardCenter.X, courtyardCenter.Y), "Emiya courtyard must connect to main arena.");
            Assert.That(nav.GroundHeight(courtyardCenter.X, courtyardCenter.Y), Is.InRange(485f, 540f));

            Assert.IsFalse(nav.IsTraversable(-9436f, 2450f), "Ryuudou West perimeter wall must block traversal.");
            Assert.IsFalse(nav.LineFree(new Vec2(-9150f, 2450f), new Vec2(-9650f, 2450f)), "Ryuudou West perimeter wall must block paths across X=-94.36m.");
        }
    }
}
