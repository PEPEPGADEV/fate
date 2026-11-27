// Created by ChatGPT/Codex.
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
    public class MapNavigationTests
    {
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

            Assert.LessOrEqual(Vec2.Distance(prediction.OwnUnit.Position, sUnit.Position), 1e-3f);
        }

        [Test]
        public void RealFuyukiNavRoutesAcrossMapWithoutEnteringObstaclesOrJumpingCliffs()
        {
            var asset = Resources.Load<TextAsset>("Maps/fuyuki.nav");
            Assert.IsNotNull(asset, "Missing Assets/Data/Resources/Maps/fuyuki.nav.bytes");
            var nav = new MapNavGrid();
            Assert.IsTrue(nav.TryLoadBytes(asset.bytes, out var err), err);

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
                Assert.IsTrue(nav.IsTraversable(hero.Position.X, hero.Position.Y), $"Step {i}: non-traversable at {hero.Position}");
                Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(hero.Position.X, hero.Position.Y));
                float h = nav.GroundHeight(hero.Position.X, hero.Position.Y);
                Assert.LessOrEqual(MathF.Abs(h - prevH), MapNavGrid.MaxStepHeight, $"Step {i}: cliff jump {prevH} -> {h} at {hero.Position}");
                prevH = h;
            }

            Assert.IsNull(hero.MoveTarget, "Hero did not finish walking from Left Spawn to Right Spawn.");
            Assert.LessOrEqual(Vec2.Distance(hero.Position, nav.NearestFree(rightSpawn, MapNavGrid.ZoneArena)), 2f);
        }

        [Test]
        public void UnreachableClicksAndIsolatedPocketsResolveInMicrosecondsOnFuyuki()
        {
            var asset = Resources.Load<TextAsset>("Maps/fuyuki.nav");
            Assert.IsNotNull(asset, "Missing Assets/Data/Resources/Maps/fuyuki.nav.bytes");
            var nav = new MapNavGrid();
            Assert.IsTrue(nav.TryLoadBytes(asset.bytes, out var err), err);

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
    }
}
