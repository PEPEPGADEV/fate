using System;
using System.Collections.Generic;
using System.IO;
using Fbt.Core;
using NUnit.Framework;
using Vec2 = System.Numerics.Vector2;

namespace Fbt.Core.Tests
{
    public partial class MapNavigationTests
    {
        static MapNavGrid LowPropGrid()
        {
            const int width = 12, height = 5, prop = 2 * width + 3;
            var nav = BuildGrid(width, height, configure: (flags, _, _, _, _) => flags[prop] = 0);
            var tops = new float[width * height];
            Array.Fill(tops, float.NegativeInfinity);
            tops[prop] = 25f;
            nav.SetJumpObstacleTops(tops);
            return nav;
        }

        [Test]
        public void FirstPersonJump_ClearsLowStreetPropAndChecksHeightAlongEntireSegment()
        {
            var nav = LowPropGrid();
            var start = nav.CellCenter(1, 2);
            var farSide = nav.CellCenter(5, 2);
            Assert.IsFalse(nav.CanTraverseJump(start, farSide, 20f, MapNavGrid.ZoneArena));
            Assert.IsTrue(nav.CanTraverseJump(start, farSide, 50f, MapNavGrid.ZoneArena));
            Assert.IsFalse(nav.CanTraverseJump(start, farSide, 50f, MapNavGrid.ZoneAotk));

            var sim = new Simulation(nav: nav);
            var billy = sim.Spawn(0, start, 1900f, 330f, Loadouts.Billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));
            for (int i = 0; i < TestTime.Ticks(0.9); i++)
            {
                Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + Vec2.UnitX * 180f, 0f, jump: i == 0)));
                sim.Step();
                if (billy.Position.X >= 3 * nav.Cell && billy.Position.X < 4 * nav.Cell)
                    Assert.GreaterOrEqual(sim.UnitHeight(billy), 25f);
            }
            Assert.Greater(billy.Position.X, 4 * nav.Cell + nav.WallMargin);
            Assert.AreEqual(start.Y, billy.Position.Y, 1e-3f, "WASD should clear the prop along the player's direction");
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f);
        }

        [Test]
        public void FirstPersonJump_StoppedOverProp_LandsOnPropAndSyncsAfterSnapshot()
        {
            var nav = LowPropGrid();
            var sim = new Simulation(nav: nav);
            var billy = sim.Spawn(0, nav.CellCenter(1, 2), 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));
            for (int i = 0; i < TestTime.Ticks(0.55) && billy.Position.X < 3.4f * nav.Cell; i++)
            {
                sim.Apply(billy, Order.MoveFacing(billy.Position + Vec2.UnitX * 180f, 0f, jump: i == 0));
                sim.Step();
            }
            Assert.GreaterOrEqual(billy.Position.X, 3.4f * nav.Cell);
            Assert.IsTrue(sim.Apply(billy, Order.StandFacing(0f)));

            var mirror = new Simulation(isAuthority: false, nav: nav);
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(writer);
                stream.Position = 0;
                using (var reader = new BinaryReader(stream)) mirror.ReadState(reader);
            }
            var replay = mirror.GetUnit(billy.Id);
            for (int i = TestTime.Ticks(0.75); i > 0; i--)
            {
                sim.Step();
                mirror.Step();
                Assert.AreEqual(billy.Position, replay.Position);
                Assert.AreEqual(sim.UnitHeight(billy), mirror.UnitHeight(replay), 0.001f);
                Assert.AreEqual(d.IsAirborne, BillyD.Of(replay).IsAirborne);
            }
            Assert.IsFalse(d.IsAirborne, "Billy must land grounded on top of the standable prop.");
            Assert.AreEqual(25f, sim.UnitHeight(billy), 1e-3f);

            // Walking off the prop smoothly drops back to walkable ground.
            var farGoal = nav.CellCenter(5, 2);
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(farGoal, 0f)));
            for (int i = 0; i < TestTime.Ticks(0.8); i++) sim.Step();
            Assert.IsFalse(d.IsAirborne);
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(billy.Position.X, billy.Position.Y));
            Assert.Greater(billy.Position.X, 4 * nav.Cell);
        }

        [Test]
        public void FirstPersonJump_LandsStandsWalksAndJumpsOffCarBesideWall()
        {
            const int width = 12, height = 6, lane = 2;
            var nav = BuildGrid(width, height, configure: (flags, _, _, _, _) =>
            {
                // 2-cell car (cols 4..5, 84u roof) parked right against a solid building wall (col 6).
                flags[lane * width + 4] = 0;
                flags[lane * width + 5] = 0;
                for (int r = 0; r < height; r++) flags[r * width + 6] = 0;
            });
            var tops = new float[width * height];
            Array.Fill(tops, float.PositiveInfinity);
            tops[lane * width + 4] = 84f;
            tops[lane * width + 5] = 84f;
            nav.SetJumpObstacleTops(tops);

            var sim = new Simulation(nav: nav);
            var billy = sim.Spawn(0, nav.CellCenter(3, lane), 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));

            // Jump onto the 84u car roof beside the solid wall.
            for (int i = 0; i < TestTime.Ticks(0.55); i++)
            {
                sim.Apply(billy, Order.MoveFacing(nav.CellCenter(5, lane), 0f, jump: i == 0));
                sim.Step();
            }
            sim.Apply(billy, Order.StandFacing(0f));
            for (int i = 0; i < TestTime.Ticks(0.5); i++) sim.Step();
            Assert.IsFalse(d.IsAirborne, "Billy must stand grounded on the 84u car roof.");
            Assert.AreEqual(84f, sim.UnitHeight(billy), 1e-2f);
            Assert.That(billy.Position.X, Is.InRange(4 * nav.Cell, 6 * nav.Cell - nav.WallMargin + 0.1f));

            // Snapshot while standing on top of the car must preserve grounded prop elevation.
            var copy = new Simulation(isAuthority: false, nav: nav);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) copy.ReadState(r);
            }
            var copyBilly = copy.GetUnit(billy.Id);
            Assert.IsFalse(BillyD.Of(copyBilly).IsAirborne);
            Assert.AreEqual(84f, copy.UnitHeight(copyBilly), 1e-2f);

            // Pressing Space on top of the car launches from 84u up past 165u.
            Assert.IsTrue(sim.Apply(billy, Order.StandFacing(0f, jump: true)));
            float peakFromCar = 0f;
            for (int i = 0; i < TestTime.Ticks(0.8); i++)
            {
                sim.Step();
                if (sim.UnitHeight(billy) > peakFromCar) peakFromCar = sim.UnitHeight(billy);
            }
            Assert.Greater(peakFromCar, 165f, "Jumping from on top of an 84u prop must launch from prop height.");
            Assert.IsFalse(d.IsAirborne);
            Assert.AreEqual(84f, sim.UnitHeight(billy), 1e-2f);

            // Walking back off the car edge drops smoothly down to street ground (0u).
            var street = nav.CellCenter(2, lane);
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(street, MathF.PI)));
            for (int i = 0; i < TestTime.Ticks(0.9); i++) sim.Step();
            Assert.IsFalse(d.IsAirborne);
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(billy.Position.X, billy.Position.Y));
            Assert.That(Vec2.Distance(street, billy.Position), Is.LessThan(2f));
        }

        [Test]
        public void FirstPersonJump_StoppedOverBareCliffDrop_GlidesToWalkableLowerGroundAfterSnapshot()
        {
            const int width = 12, height = 5, cliffCol = 4, lane = 2;
            const float plateau = 128f;
            var nav = BuildGrid(width, height, configure: (flags, _, heights, hw, _) =>
            {
                for (int r = 0; r < height; r++)
                {
                    for (int c = 0; c < cliffCol; c++) SetCellHeight(heights, hw, c, r, plateau);
                    flags[r * width + cliffCol] = 0;
                }
                for (int c = cliffCol; c < cliffCol + 3; c++)
                    SetCellHeight(heights, hw, c, height - 1, plateau - (c - cliffCol + 1) * 32f);
                flags[(height - 1) * width + cliffCol] = MapNavGrid.NavWalkable;
            });
            var tops = new float[width * height];
            Array.Fill(tops, float.PositiveInfinity);
            tops[lane * width + cliffCol] = float.NegativeInfinity; // bare cliff ledge
            nav.SetJumpObstacleTops(tops);

            var sim = new Simulation(nav: nav);
            var billy = sim.Spawn(0, nav.CellCenter(cliffCol - 1, lane), 1900f, 330f, Loadouts.Billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));

            for (int i = 0; i < TestTime.Ticks(0.45) && billy.Position.X < (cliffCol + 0.4f) * nav.Cell; i++)
            {
                sim.Apply(billy, Order.MoveFacing(billy.Position + Vec2.UnitX * 180f, 0f, jump: i == 0));
                sim.Step();
            }
            Assert.GreaterOrEqual(billy.Position.X, (cliffCol + 0.4f) * nav.Cell);
            Assert.IsTrue(sim.Apply(billy, Order.StandFacing(0f)));

            var mirror = new Simulation(isAuthority: false, nav: nav);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) sim.WriteState(w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms)) mirror.ReadState(r);
            }
            var replay = mirror.GetUnit(billy.Id);
            for (int i = 0; i < TestTime.Ticks(1.0); i++)
            {
                sim.Step();
                mirror.Step();
                Assert.AreEqual(billy.Position, replay.Position);
                Assert.AreEqual(sim.UnitHeight(billy), mirror.UnitHeight(replay), 0.001f);
            }
            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(billy.Position.X, billy.Position.Y));
            Assert.Greater(billy.Position.X, (cliffCol + 1) * nav.Cell);
        }

        [Test]
        public void FirstPersonJump_BlocksIsolatedPocketAndKnockbackSettlesInTakeoffComponent()
        {
            const int width = 12, height = 5, lane = 2, propCol = 3;
            var nav = BuildGrid(width, height, configure: (flags, _, _, _, _) =>
            {
                for (int r = 0; r < height; r++)
                    for (int c = propCol; c < width; c++) flags[r * width + c] = 0;
                // Isolated 1-cell trap pocket immediately behind the low prop at col 4.
                flags[lane * width + 4] = MapNavGrid.NavWalkable;
            });
            var tops = new float[width * height];
            Array.Fill(tops, float.PositiveInfinity);
            tops[lane * width + propCol] = 25f;
            nav.SetJumpObstacleTops(tops);

            var start = nav.CellCenter(1, lane);
            var pocket = nav.CellCenter(4, lane);
            ushort startComp = nav.ComponentId(start.X, start.Y);
            Assert.AreNotEqual(startComp, nav.ComponentId(pocket.X, pocket.Y));

            var sim = new Simulation(nav: nav);
            var billy = sim.Spawn(0, start, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, nav.CellCenter(0, lane), 1900f, 330f, Loadouts.Proto);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));

            // Jumping straight toward the isolated pocket may land on the 25u prop, but must NEVER enter the pocket.
            for (int i = 0; i < TestTime.Ticks(1.0); i++)
            {
                sim.Apply(billy, Order.MoveFacing(pocket, 0f, jump: i == 0));
                sim.Step();
                if (nav.IsWalkablePoint(billy.Position.X, billy.Position.Y))
                    Assert.AreEqual(startComp, nav.ComponentId(billy.Position.X, billy.Position.Y));
            }
            Assert.Less(billy.Position.X, 4 * nav.Cell);

            // Getting knocked back toward the pocket while on the prop must settle strictly inside startComp, never the pocket.
            sim.ApplyKnockback(billy, enemy, Vec2.UnitX, 120f, 0.2f);
            for (int i = 0; i < TestTime.Ticks(0.4); i++) sim.Step();
            Assert.IsTrue(nav.IsWalkablePoint(billy.Position.X, billy.Position.Y));
            Assert.AreEqual(startComp, nav.ComponentId(billy.Position.X, billy.Position.Y),
                "Knockback from an elevated prop must never snap Billy into an isolated pocket.");

            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(start, MathF.PI)));
            for (int i = 0; i < TestTime.Ticks(0.8); i++) sim.Step();
            Assert.That(Vec2.Distance(start, billy.Position), Is.LessThan(2f), "Billy must remain free to walk back.");
        }

        [Test]
        public void FuyukiFirstPersonJump_CannotDropIntoTreePocketBesideNorthwestStairs()
        {
            var start = fuyukiNav.CellCenter(89, 214);
            var pocket = fuyukiNav.CellCenter(86, 214);
            Assert.IsTrue(fuyukiNav.IsWalkablePoint(pocket.X, pocket.Y));
            Assert.AreNotEqual(fuyukiNav.ComponentId(start.X, start.Y), fuyukiNav.ComponentId(pocket.X, pocket.Y));
            var sim = new Simulation(nav: fuyukiNav);
            var billy = sim.Spawn(0, start, 1900f, 330f, Loadouts.Billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(pocket, MathF.PI, jump: true)));
            for (int i = 0; i < TestTime.Ticks(1.2); i++) sim.Step();
            if (fuyukiNav.IsWalkablePoint(billy.Position.X, billy.Position.Y))
                Assert.AreEqual(fuyukiNav.ComponentId(start.X, start.Y),
                    fuyukiNav.ComponentId(billy.Position.X, billy.Position.Y));
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(start, 0f)));
            for (int i = 0; i < TestTime.Ticks(0.8); i++) sim.Step();
            Assert.That(Vec2.Distance(start, billy.Position), Is.LessThan(2f));
        }

        [TestCase(199, 112, 1, 0)]
        [TestCase(269, 120, 0, -1)]
        public void FuyukiFirstPersonJump_ReachesGroundAcrossBlockedCell(int col, int row, int dx, int dy)
        {
            var start = fuyukiNav.CellCenter(col, row);
            var goal = fuyukiNav.CellCenter(col + 4 * dx, row + 4 * dy);
            Assert.IsFalse(fuyukiNav.LineFree(start, goal));
            var sim = new Simulation(nav: fuyukiNav);
            var billy = sim.Spawn(0, start, 1900f, 330f, Loadouts.Billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));
            Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(goal, MathF.Atan2(dy, dx), jump: true)));
            for (int i = 0; i < TestTime.Ticks(1.2); i++) sim.Step();
            Assert.That(Vec2.Distance(goal, billy.Position), Is.LessThan(1f));
            Assert.AreEqual(0f, sim.UnitHeight(billy));
        }

        [Test]
        public void FuyukiFirstPersonJump_CanStandOnCarsAndBenchesAndNeverTrapsInIsolatedPockets()
        {
            // Find main arena component on real Fuyuki nav.
            var counts = new Dictionary<ushort, int>();
            for (int r = 0; r < fuyukiNav.Height; r++)
            for (int c = 0; c < fuyukiNav.Width; c++)
            {
                int idx = r * fuyukiNav.Width + c;
                if (fuyukiNav.Zones[idx] != MapNavGrid.ZoneArena || !fuyukiNav.IsCellTraversable(c, r)) continue;
                var cc = fuyukiNav.CellCenter(c, r);
                ushort cid = fuyukiNav.ComponentId(cc.X, cc.Y);
                counts[cid] = counts.TryGetValue(cid, out int cur) ? cur + 1 : 1;
            }
            ushort mainComp = 0; int mainCnt = 0;
            foreach (var kv in counts) if (kv.Value > mainCnt) { mainCnt = kv.Value; mainComp = kv.Key; }

            // 1. Verify majority of real Fuyuki cars and non-walkable benches can be jumped onto and stood on.
            int standableCars = 0, testedCars = 0;
            int standableBenches = 0, testedBenches = 0;
            for (int i = 0; i < fuyukiNav.Props.Length; i++)
            {
                var p = fuyukiNav.Props[i];
                if (p.Kind != MapPropKind.Car && p.Kind != MapPropKind.Bench) continue;
                if (fuyukiNav.IsWalkablePoint(p.Position.X, p.Position.Y)) continue;

                var launch = fuyukiNav.NearestFreeInComponent(p.Position, mainComp, MapNavGrid.ZoneArena);
                if (Vec2.Distance(launch, p.Position) > 160f) continue;

                if (p.Kind == MapPropKind.Car) testedCars++;
                else testedBenches++;

                var sim = new Simulation(nav: fuyukiNav);
                var billy = sim.Spawn(0, launch, 1900f, 330f, Loadouts.Billy);
                var d = BillyD.Of(billy);
                sim.AddTalentCurrency(billy, TalentTier.Red, 1);
                sim.UnlockTalent(billy, BillyTalents.FirstPerson);

                float yaw = MathF.Atan2(p.Position.Y - launch.Y, p.Position.X - launch.X);
                for (int t = 0; t < TestTime.Ticks(0.55); t++)
                {
                    sim.Apply(billy, Order.MoveFacing(p.Position, yaw, jump: t == 0));
                    sim.Step();
                }
                sim.Apply(billy, Order.StandFacing(yaw));
                for (int t = 0; t < TestTime.Ticks(0.45); t++) sim.Step();

                if (!d.IsAirborne && sim.UnitHeight(billy) > 10f)
                {
                    if (p.Kind == MapPropKind.Car) standableCars++;
                    else standableBenches++;
                }

                // Must always be able to return to playable mainComp ground (if launch was on a higher cliff
                // above this bench, step off onto the lower quay / nearest reachable side).
                var returnGoal = fuyukiNav.GroundHeight(launch.X, launch.Y) > fuyukiNav.GroundHeight(billy.Position.X, billy.Position.Y) + sim.UnitHeight(billy) + 36f
                    ? FindNearestReachableWalkable(fuyukiNav, billy.Position, fuyukiNav.GroundHeight(billy.Position.X, billy.Position.Y) + sim.UnitHeight(billy) + 36f, mainComp)
                    : launch;
                float backYaw = MathF.Atan2(returnGoal.Y - billy.Position.Y, returnGoal.X - billy.Position.X);
                for (int t = 0; t < TestTime.Ticks(1.1); t++)
                {
                    if (t == 0 || (t == 25 && !fuyukiNav.IsWalkablePoint(billy.Position.X, billy.Position.Y)))
                        sim.Apply(billy, Order.MoveFacing(returnGoal, backYaw, jump: t == 25));
                    sim.Step();
                }
                Assert.IsTrue(fuyukiNav.IsWalkablePoint(billy.Position.X, billy.Position.Y),
                    $"Billy got stuck returning from {p.Kind} #{p.Id} at {p.Position} -> {returnGoal}.");
                Assert.AreEqual(mainComp, fuyukiNav.ComponentId(billy.Position.X, billy.Position.Y));
            }
            Assert.GreaterOrEqual(standableCars, Math.Max(1, testedCars - 2),
                $"Expected most Fuyuki cars to be jump-standable (got {standableCars}/{testedCars}).");
            Assert.GreaterOrEqual(standableBenches, 12,
                $"Expected all ground-level blocked Fuyuki benches to be jump-standable (got {standableBenches}/{testedBenches}).");

            // 2. Stress-test jumping toward EVERY isolated trap pocket on Fuyuki: must NEVER enter any pocket.
            int pocketsChecked = 0;
            for (int r = 1; r < fuyukiNav.Height - 1; r++)
            for (int c = 1; c < fuyukiNav.Width - 1; c++)
            {
                int idx = r * fuyukiNav.Width + c;
                if (fuyukiNav.Zones[idx] != MapNavGrid.ZoneArena || !fuyukiNav.IsCellTraversable(c, r)) continue;
                var pocket = fuyukiNav.CellCenter(c, r);
                ushort cid = fuyukiNav.ComponentId(pocket.X, pocket.Y);
                if (cid == 0 || cid == mainComp) continue;
                var launch = fuyukiNav.NearestFreeInComponent(pocket, mainComp, MapNavGrid.ZoneArena);
                if (Vec2.Distance(launch, pocket) > 220f) continue;
                pocketsChecked++;

                var sim = new Simulation(nav: fuyukiNav);
                var billy = sim.Spawn(0, launch, 1900f, 330f, Loadouts.Billy);
                sim.AddTalentCurrency(billy, TalentTier.Red, 1);
                sim.UnlockTalent(billy, BillyTalents.FirstPerson);
                float yaw = MathF.Atan2(pocket.Y - launch.Y, pocket.X - launch.X);
                for (int t = 0; t < TestTime.Ticks(0.9); t++)
                {
                    sim.Apply(billy, Order.MoveFacing(pocket, yaw, jump: t == 0));
                    sim.Step();
                    if (fuyukiNav.IsWalkablePoint(billy.Position.X, billy.Position.Y))
                        Assert.AreEqual(mainComp, fuyukiNav.ComponentId(billy.Position.X, billy.Position.Y),
                            $"Billy entered isolated trap pocket ({c},{r}) comp={cid} from {launch}.");
                }
            }
            Assert.Greater(pocketsChecked, 10, "Expected Fuyuki isolated pocket stress test to exercise real pockets.");
        }

        static Vec2 FindNearestReachableWalkable(MapNavGrid nav, Vec2 from, float maxGroundZ, ushort mainComp)
        {
            nav.CellOf(from.X, from.Y, out int sc, out int sr);
            Vec2 best = from;
            float bestD2 = float.PositiveInfinity;
            for (int dr = -6; dr <= 6; dr++)
            for (int dc = -6; dc <= 6; dc++)
            {
                int c = sc + dc, r = sr + dr;
                if (!nav.IsCellTraversable(c, r) || nav.Zones[r * nav.Width + c] != MapNavGrid.ZoneArena) continue;
                var cc = nav.CellCenter(c, r);
                if (nav.ComponentId(cc.X, cc.Y) != mainComp) continue;
                if (nav.CellCenterHeight(c, r) > maxGroundZ) continue;
                float d2 = Vec2.DistanceSquared(from, cc);
                if (d2 < bestD2) { bestD2 = d2; best = cc; }
            }
            return best;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FirstPersonJumpFromPlateau_PreservesWorldHeightAndRespectsFence(bool fenced)
        {
            const int width = 12, height = 5, edge = 4;
            const float plateau = 128f;
            var nav = BuildGrid(width, height, configure: (flags, _, heights, hw, _) =>
            {
                for (int r = 0; r < height; r++)
                {
                    for (int c = 0; c < edge; c++)
                        SetCellHeight(heights, hw, c, r, plateau);
                    if (fenced) flags[r * width + edge] = 0;
                }
                // A staircase away from the test lane connects the two tiers.
                for (int c = edge; c < edge + 3; c++)
                    SetCellHeight(heights, hw, c, height - 1, plateau - (c - edge + 1) * 32f);
                flags[(height - 1) * width + edge] = MapNavGrid.NavWalkable;
            });
            var sim = new Simulation(nav: nav);
            var billy = sim.Spawn(0, nav.CellCenter(edge - 1, 2), 1900f, 330f, Loadouts.Billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));

            float previousZ = plateau;
            float firstLowGroundZ = float.NaN;
            for (int i = 0; i < TestTime.Ticks(1.05); i++)
            {
                Assert.IsTrue(sim.Apply(billy, Order.MoveFacing(billy.Position + Vec2.UnitX * 180f, 0f, jump: i == 0)));
                sim.Step();
                float ground = nav.GroundHeight(billy.Position.X, billy.Position.Y);
                float z = ground + sim.UnitHeight(billy);
                // Landing 128 units below takeoff gives a maximum fall speed of ~862 units/s.
                Assert.Less(MathF.Abs(z - previousZ), 920f * Simulation.TickDt, "Vertical discontinuity at the edge");
                if (ground < 1f && float.IsNaN(firstLowGroundZ)) firstLowGroundZ = z;
                previousZ = z;
            }

            Assert.AreEqual(0f, sim.UnitHeight(billy), 1e-3f);
            Assert.IsTrue(nav.IsWalkablePoint(billy.Position.X, billy.Position.Y));
            if (fenced)
            {
                Assert.Less(billy.Position.X, edge * nav.Cell);
                Assert.IsTrue(float.IsNaN(firstLowGroundZ));
            }
            else
            {
                Assert.Greater(billy.Position.X, (edge + 1) * nav.Cell);
                Assert.Greater(firstLowGroundZ, plateau, "Billy reached lower terrain during the rising part of the jump");

                // Cannot climb straight back UP the sheer 128u cliff from lower ground.
                var lowStart = nav.CellCenter(edge + 1, 2);
                var simUp = new Simulation(nav: nav);
                var climber = simUp.Spawn(0, lowStart, 1900f, 330f, Loadouts.Billy);
                simUp.AddTalentCurrency(climber, TalentTier.Red, 1);
                simUp.UnlockTalent(climber, BillyTalents.FirstPerson);
                for (int i = 0; i < TestTime.Ticks(1.0); i++)
                {
                    simUp.Apply(climber, Order.MoveFacing(nav.CellCenter(edge - 1, 2), MathF.PI, jump: i == 0));
                    simUp.Step();
                }
                Assert.GreaterOrEqual(climber.Position.X, edge * nav.Cell,
                    "Billy must not jump straight up a sheer 128u cliff wall from lower ground.");
            }
        }

        [Test]
        public void FirstPersonJump_DropOntoSteppedLedgeBesideHigherWall_NeverGluesOrStucks()
        {
            // Reproduces dropping off a highground (col 3 = 768u) across an upper retaining wall (col 4 = 768u)
            // onto a lower ledge (col 5 = 568u, 200u drop) while horizontally overlapping col 4's WallMargin.
            const int width = 16, height = 6, lane = 2;
            var nav = BuildGrid(width, height, configure: (flags, _, heights, hw, _) =>
            {
                for (int r = 0; r < height; r++)
                {
                    for (int c = 0; c <= 3; c++) SetCellHeight(heights, hw, c, r, 768f);
                    for (int c = 4; c < width; c++) SetCellHeight(heights, hw, c, r, 256f);
                }
                for (int r = 0; r < height - 1; r++)
                {
                    flags[r * width + 4] = 0;
                    flags[r * width + 5] = 0;
                }
                // 12-cell smooth ramp along bottom row connecting 768 -> 256 (step 42.7u <= 48u).
                for (int c = 4; c < width; c++)
                    SetCellHeight(heights, hw, c, height - 1, MathF.Max(256f, 768f - (c - 3) * 42.7f));
            });
            var tops = new float[width * height];
            Array.Fill(tops, float.PositiveInfinity);
            tops[lane * width + 4] = 768.5f;
            tops[lane * width + 5] = 568.5f;
            nav.SetJumpObstacleTops(tops);

            var start = nav.CellCenter(3, lane);
            var lowerStreet = nav.CellCenter(8, lane);
            ushort mainComp = nav.ComponentId(start.X, start.Y);
            Assert.AreEqual(mainComp, nav.ComponentId(lowerStreet.X, lowerStreet.Y));

            var sim = new Simulation(nav: nav);
            var billy = sim.Spawn(0, start, 1900f, 330f, Loadouts.Billy);
            var d = BillyD.Of(billy);
            Assert.IsTrue(sim.AddTalentCurrency(billy, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(billy, BillyTalents.FirstPerson));

            // Jump just past the 768.5 wall edge so Billy descends directly onto the 568.5 ledge beside col 4.
            for (int i = 0; i < TestTime.Ticks(0.55) && billy.Position.X < 5.12f * nav.Cell; i++)
            {
                sim.Apply(billy, Order.MoveFacing(lowerStreet, 0f, jump: i == 0));
                sim.Step();
            }
            sim.Apply(billy, Order.StandFacing(0f));
            for (int i = 0; i < TestTime.Ticks(0.9); i++) sim.Step();

            // Must NEVER be glued to the 768.5 wall — walking toward the lower street must immediately free Billy.
            for (int i = 0; i < TestTime.Ticks(1.2); i++)
            {
                sim.Apply(billy, Order.MoveFacing(lowerStreet, 0f));
                sim.Step();
            }
            Assert.IsFalse(d.IsAirborne, "Billy must finish descending onto lower street.");
            Assert.IsTrue(nav.IsWalkablePoint(billy.Position.X, billy.Position.Y),
                $"Billy got stuck on stepped ledge at {billy.Position} H={sim.UnitHeight(billy)}.");
            Assert.AreEqual(mainComp, nav.ComponentId(billy.Position.X, billy.Position.Y));
            Assert.Greater(billy.Position.X, 6 * nav.Cell, "Billy must move freely away from the stepped retaining wall.");
        }
    }
}
