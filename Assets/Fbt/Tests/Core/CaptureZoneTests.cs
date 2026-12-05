using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class CaptureZoneTests
    {
        MapNavGrid fuyukiNav;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            TestData.EnsureNpcLoaded();
            fuyukiNav = TestData.FuyukiNav();
        }

        static byte[] Snapshot(Simulation s)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) s.ReadState(r);
        }

        static Vector2[] MakeGrid()
        {
            var grid = new Vector2[RoundState.ZoneSlotCount];
            for (int c = 0; c < RoundState.ZoneColumnCount; c++)
                for (int r = 0; r < RoundState.ZoneRowCount; r++)
                    grid[RoundState.ZoneSlotIndex(c, r)] = new Vector2((c - 2) * 2000f, (r - 1) * 2000f);
            return grid;
        }

        [Test]
        public void ScoreDiff_MapsToFiveProximityColumns()
        {
            Assert.AreEqual(0, RoundState.ColumnForScoreDiff(0, 4), "Team 0 behind by > 3 -> col 0");
            Assert.AreEqual(0, RoundState.ColumnForScoreDiff(2, 7), "Team 0 behind by 5 -> col 0");
            Assert.AreEqual(1, RoundState.ColumnForScoreDiff(0, 3), "Team 0 behind by 3 -> col 1");
            Assert.AreEqual(1, RoundState.ColumnForScoreDiff(2, 3), "Team 0 behind by 1 -> col 1");
            Assert.AreEqual(2, RoundState.ColumnForScoreDiff(0, 0), "Tied 0-0 -> col 2");
            Assert.AreEqual(2, RoundState.ColumnForScoreDiff(5, 5), "Tied 5-5 -> col 2");
            Assert.AreEqual(3, RoundState.ColumnForScoreDiff(1, 0), "Team 1 behind by 1 -> col 3");
            Assert.AreEqual(3, RoundState.ColumnForScoreDiff(6, 3), "Team 1 behind by 3 -> col 3");
            Assert.AreEqual(4, RoundState.ColumnForScoreDiff(4, 0), "Team 1 behind by > 3 -> col 4");
            Assert.AreEqual(4, RoundState.ColumnForScoreDiff(9, 2), "Team 1 behind by 7 -> col 4");
        }

        [Test]
        public void DynamicZones_ShiftByScore_RollAllThreeLanes_PauseDuringBuyPhase_AndRoundTripSnapshots()
        {
            var sim = new Simulation();
            var grid = MakeGrid();
            var s0 = new Vector2(-5000f, 0f);
            var s1 = new Vector2(5000f, 0f);
            var h0 = sim.Spawn(0, s0, 2000f, 300f, Loadouts.Ikki);
            var h1 = sim.Spawn(1, s1, 2000f, 300f, Loadouts.Zenitsu);
            sim.StartMatch(s0, s1, startRoundImmediately: true, buyTime: 5f, captureZoneGrid: grid,
                zoneActivationDelay: RoundState.DefaultZoneActivationDelay, zoneRngSeed: 12345u);

            // Round 1 (0-0): tied column 2, activation timer frozen during buy phase.
            Assert.AreEqual(2, sim.Rounds.ZoneColumn);
            Assert.That(sim.Rounds.ZoneRow, Is.InRange(0, 2));
            Assert.AreEqual(grid[RoundState.ZoneSlotIndex(2, sim.Rounds.ZoneRow)], sim.Rounds.ZoneCenter);
            Assert.IsTrue(sim.Rounds.InBuyPhase);
            Assert.IsFalse(sim.Rounds.IsCaptureZoneActive);
            for (int i = 0; i < Ticks(3.0); i++) sim.Step();
            Assert.AreEqual(RoundState.DefaultZoneActivationDelay, sim.Rounds.ZoneActivationRemaining, 0.001f,
                "Activation countdown must stay frozen during Buy Phase");

            // Snapshot round-trip while pending (during buy phase).
            var pendingBytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, pendingBytes);
            CollectionAssert.AreEqual(pendingBytes, Snapshot(mirror));
            Assert.AreEqual(sim.Rounds.ZoneColumn, mirror.Rounds.ZoneColumn);
            Assert.AreEqual(sim.Rounds.ZoneRow, mirror.Rounds.ZoneRow);
            Assert.AreEqual(sim.Rounds.ZoneActivationRemaining, mirror.Rounds.ZoneActivationRemaining, 1e-4f);
            Assert.IsFalse(mirror.Rounds.IsCaptureZoneActive);

            // Exit buy phase (2.2s more) + wait full activation delay -> zone activates and round-trips active state.
            for (int i = 0; i < Ticks(2.2 + RoundState.DefaultZoneActivationDelay); i++) sim.Step();
            Assert.IsTrue(sim.Rounds.IsCaptureZoneActive);
            h0.Position = sim.Rounds.ZoneCenter;
            for (int i = 0; i < Ticks(4.0); i++) sim.Step();
            Assert.AreEqual(4f, sim.Rounds.ZoneProgress0, 0.15f);
            var activeBytes = Snapshot(sim);
            Restore(mirror, activeBytes);
            CollectionAssert.AreEqual(activeBytes, Snapshot(mirror));
            Assert.IsTrue(mirror.Rounds.IsCaptureZoneActive);
            Assert.AreEqual(sim.Rounds.ZoneProgress0, mirror.Rounds.ZoneProgress0, 1e-4f);

            // Verify all 3 vertical lanes are hit across multiple tied rounds.
            var seenRows = new HashSet<int> { sim.Rounds.ZoneRow };
            for (int i = 0; i < 24 && seenRows.Count < RoundState.ZoneRowCount; i++)
            {
                sim.RestartRound();
                Assert.AreEqual(2, sim.Rounds.ZoneColumn);
                seenRows.Add(sim.Rounds.ZoneRow);
            }
            Assert.AreEqual(RoundState.ZoneRowCount, seenRows.Count, "Random vertical lane must visit Bot, Mid, and Top");

            // Team 1 wins 1 -> 0-1 (Team 0 behind by 1 <= 3) -> col 1.
            sim.EndRound(1); sim.Step();
            Assert.AreEqual(1, sim.Rounds.ZoneColumn);
            Assert.AreEqual(grid[RoundState.ZoneSlotIndex(1, sim.Rounds.ZoneRow)], sim.Rounds.ZoneCenter);

            // Team 1 wins 2 more -> 0-3 (Team 0 behind by 3 <= 3) -> still col 1.
            sim.EndRound(1); sim.Step();
            sim.EndRound(1); sim.Step();
            Assert.AreEqual(1, sim.Rounds.ZoneColumn);

            // Team 1 wins 1 more -> 0-4 (Team 0 behind by > 3) -> col 0 (closest to Team 0).
            sim.EndRound(1); sim.Step();
            Assert.AreEqual(0, sim.Rounds.ZoneColumn);
            Assert.AreEqual(grid[RoundState.ZoneSlotIndex(0, sim.Rounds.ZoneRow)], sim.Rounds.ZoneCenter);

            // Team 0 catches up to 4-4 -> back to col 2.
            for (int i = 0; i < 4; i++) { sim.EndRound(0); sim.Step(); }
            Assert.AreEqual(2, sim.Rounds.ZoneColumn);

            // Team 0 leads 5-4 -> col 3; leads 8-4 -> col 4 (closest to Team 1).
            sim.EndRound(0); sim.Step();
            Assert.AreEqual(3, sim.Rounds.ZoneColumn);
            for (int i = 0; i < 3; i++) { sim.EndRound(0); sim.Step(); }
            Assert.AreEqual(4, sim.Rounds.ZoneColumn);
            Assert.AreEqual(grid[RoundState.ZoneSlotIndex(4, sim.Rounds.ZoneRow)], sim.Rounds.ZoneCenter);

            // Rematch resets scores to 0-0 -> back to col 2 and fresh activation timer.
            sim.Rematch();
            Assert.AreEqual(2, sim.Rounds.ZoneColumn);
            Assert.AreEqual(RoundState.DefaultZoneActivationDelay, sim.Rounds.ZoneActivationRemaining, 0.01f);
            Assert.AreEqual(0f, sim.Rounds.ZoneProgress0, 0.001f);
            Assert.AreEqual(0f, h1.ZoneContestSeconds, 0.001f);
        }

        [Test]
        public void Fuyuki_AllFifteenCaptureZones_AreWalkable_AndReachableBySlowestHeroBeforeCapture()
        {
            ParseFuyukiMetadata(out var spawn0, out var spawn1, out var zones);
            Assert.AreEqual(RoundState.ZoneSlotCount, zones.Count, "FuyukiMetadata must define 15 (5x3) capture zones");

            // Find slowest playable hero movement speed from KV data (Ikki = 300 u/s).
            float slowestSpeed = float.MaxValue;
            foreach (var loadout in Loadouts.PlayableHeroes)
            {
                var kv = HeroData.Hero(Loadouts.HeroKey(loadout));
                float ms = Kv1.Float(kv, "MovementSpeed", 300f);
                if (ms < slowestSpeed) slowestSpeed = ms;
            }
            Assert.Greater(slowestSpeed, 0f);

            var s0Free = fuyukiNav.NearestFree(spawn0, MapNavGrid.ZoneArena);
            var s1Free = fuyukiNav.NearestFree(spawn1, MapNavGrid.ZoneArena);
            ushort mainComp = fuyukiNav.ComponentId(s0Free.X, s0Free.Y);
            Assert.AreEqual(mainComp, fuyukiNav.ComponentId(s1Free.X, s1Free.Y));

            float r = RoundState.DefaultZoneRadius;
            for (int i = 0; i < zones.Count; i++)
            {
                int col = i / RoundState.ZoneRowCount;
                int row = i % RoundState.ZoneRowCount;
                var z = zones[i];

                Assert.IsTrue(fuyukiNav.IsTraversableInZone(z.X, z.Y, MapNavGrid.ZoneArena),
                    $"Zone C{col}R{row} ({z.X:0},{z.Y:0}) must be walkable inside ZoneArena");
                Assert.AreEqual(mainComp, fuyukiNav.ComponentId(z.X, z.Y),
                    $"Zone C{col}R{row} ({z.X:0},{z.Y:0}) must be in main spawn component");
                Assert.Greater(Vector2.Distance(s0Free, z), r, $"Team 0 must not spawn inside zone C{col}R{row}");
                Assert.Greater(Vector2.Distance(s1Free, z), r, $"Team 1 must not spawn inside zone C{col}R{row}");

                float t0 = MeasureWalkTimeToZoneEdge(s0Free, z, r, slowestSpeed);
                float t1 = MeasureWalkTimeToZoneEdge(s1Free, z, r, slowestSpeed);
                float tNear = MathF.Min(t0, t1);
                float tFar = MathF.Max(t0, t1);
                float earliestCaptureDone = MathF.Max(RoundState.DefaultZoneActivationDelay, tNear) + RoundState.ZoneCaptureTime;
                float margin = earliestCaptureDone - tFar;

                Assert.GreaterOrEqual(margin, 3.0f,
                    $"Zone C{col}R{row} ({z.X:0},{z.Y:0}): slowest hero ({slowestSpeed:0} u/s) far walk {tFar:0.1}s vs capture finish {earliestCaptureDone:0.1}s (margin {margin:+0.1}s < 3.0s)");

                if (col == 2)
                {
                    Assert.LessOrEqual(MathF.Abs(t0 - t1), 2.5f,
                        $"Tied center zone C2R{row} ({z.X:0},{z.Y:0}) should be balanced between spawns (t0={t0:0.1}s, t1={t1:0.1}s)");
                }
            }
        }

        float MeasureWalkTimeToZoneEdge(Vector2 start, Vector2 zoneCenter, float zoneRadius, float moveSpeed)
        {
            var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var u = sim.Spawn(0, start, 2000f, moveSpeed, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(u, Order.Move(zoneCenter)), $"Move order to {zoneCenter} failed");
            float rSq = zoneRadius * zoneRadius;
            int maxTicks = Ticks(65.0);
            for (int t = 1; t <= maxTicks; t++)
            {
                sim.Step();
                if (Vector2.DistanceSquared(u.Position, zoneCenter) <= rSq)
                    return t * Simulation.TickDt;
                if (!u.MoveTarget.HasValue)
                    sim.Apply(u, Order.Move(zoneCenter));
            }
            Assert.Fail($"Unit at {start} could not walk to zone {zoneCenter} within 65s (ended at {u.Position})");
            return 999f;
        }

        static void ParseFuyukiMetadata(out Vector2 leftSpawn, out Vector2 rightSpawn, out List<Vector2> zones)
        {
            string text = File.ReadAllText("Assets/Art/Maps/Fuyuki/FuyukiMetadata.asset");
            leftSpawn = AveragePoints(ExtractSection(text, "LeftSpawns:", "RightSpawns:"));
            rightSpawn = AveragePoints(ExtractSection(text, "RightSpawns:", "OverrideCaptureZone:"));
            zones = ParsePoints(ExtractSection(text, "CaptureZonePositions:", "NavHeader:"));
        }

        static string ExtractSection(string text, string startMarker, string endMarker)
        {
            int a = text.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(a, 0, $"Missing {startMarker} in FuyukiMetadata.asset");
            int b = text.IndexOf(endMarker, a + startMarker.Length, StringComparison.Ordinal);
            Assert.Greater(b, a, $"Missing {endMarker} in FuyukiMetadata.asset");
            return text.Substring(a + startMarker.Length, b - (a + startMarker.Length));
        }

        static List<Vector2> ParsePoints(string section)
        {
            var list = new List<Vector2>();
            var matches = Regex.Matches(section, @"x:\s*([-0-9.]+),\s*y:\s*([-0-9.]+)");
            foreach (Match m in matches)
            {
                float x = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                float y = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                list.Add(new Vector2(x, y));
            }
            return list;
        }

        static Vector2 AveragePoints(string section)
        {
            var pts = ParsePoints(section);
            Assert.Greater(pts.Count, 0);
            Vector2 sum = default;
            foreach (var p in pts) sum += p;
            return sum / pts.Count;
        }
    }
}
