using System;
using System.Diagnostics;
using System.IO;
using Fbt.Core;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.Core.Tests
{
    public class MapNavGridTests
    {
        MapNavGrid fuyukiGrid;

        [OneTimeSetUp]
        public void LoadFuyukiNav() => fuyukiGrid = TestData.FuyukiNav();

        [Test]
        public void RoundTripAndBilinearGroundHeightWork()
        {
            byte[] flags =
            {
                MapNavGrid.NavWalkable,
                MapNavGrid.NavWalkable | MapNavGrid.NavTree,
                0,
                MapNavGrid.NavWalkable,
            };
            byte[] zones =
            {
                MapNavGrid.ZoneArena,
                MapNavGrid.ZoneArena,
                MapNavGrid.ZoneOutside,
                MapNavGrid.ZoneAotk,
            };
            float[] heights =
            {
                100f, 200f,
                300f, 500f,
            };

            var grid = MapNavGrid.Create(2, 2, 64f, -64f, -64f, 2, 2, 32f, flags, zones, heights);
            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                grid.WriteBytes(bw);
                bytes = ms.ToArray();
            }

            var loaded = new MapNavGrid();
            Assert.IsTrue(loaded.TryLoadBytes(bytes, out var err), err);
            Assert.AreEqual(2, loaded.Width);
            Assert.AreEqual(2, loaded.Height);
            Assert.AreEqual(64f, loaded.Cell);
            Assert.AreEqual(-64f, loaded.OriginX);
            Assert.AreEqual(-64f, loaded.OriginY);

            // Height cell centers: (-48, -48)=100, (-16, -48)=200, (-48, -16)=300, (-16, -16)=500
            Assert.AreEqual(100f, loaded.GroundHeight(-48f, -48f), 1e-3f);
            Assert.AreEqual(500f, loaded.GroundHeight(-16f, -16f), 1e-3f);
            Assert.AreEqual(275f, loaded.GroundHeight(-32f, -32f), 1e-3f);
            // Clamps outside bounds
            Assert.AreEqual(100f, loaded.GroundHeight(-1000f, -1000f), 1e-3f);

            Assert.IsTrue(loaded.IsTraversable(-32f, -32f));
            Assert.IsTrue(loaded.HasTree(10f, -32f));
            Assert.IsFalse(loaded.IsTraversable(10f, -32f));
            Assert.IsTrue(loaded.IsBlocked(-32f, 10f));
            Assert.AreEqual(MapNavGrid.ZoneAotk, loaded.ZoneId(10f, 10f));
            Assert.AreEqual(MapNavGrid.ZoneOutside, loaded.ZoneId(500f, 500f));
        }

        [Test]
        public void RejectsInvalidHeaderOrTruncatedPayload()
        {
            var grid = new MapNavGrid();
            Assert.IsFalse(grid.TryLoadBytes(new byte[8], out _));

            byte[] badMagic = new byte[40];
            badMagic[0] = (byte)'B';
            Assert.IsFalse(grid.TryLoadBytes(badMagic, out _));
        }

        [Test]
        public void LoadsFuyukiNavFromResourcesWithExpectedZonesAndElevations()
        {
            var grid = fuyukiGrid;
            Assert.AreEqual(305, grid.Width);
            Assert.AreEqual(360, grid.Height);
            Assert.AreEqual(610, grid.HeightWidth);
            Assert.AreEqual(720, grid.HeightHeight);

            int arenaCount = 0, aotkCount = 0, ubwCount = 0;
            for (int i = 0; i < grid.Zones.Length; i++)
            {
                if (grid.Zones[i] == MapNavGrid.ZoneArena) arenaCount++;
                else if (grid.Zones[i] == MapNavGrid.ZoneAotk) aotkCount++;
                else if (grid.Zones[i] == MapNavGrid.ZoneUbw) ubwCount++;
            }
            Assert.Greater(arenaCount, 20000);
            Assert.Greater(aotkCount, 500);
            Assert.Greater(ubwCount, 500);

            Assert.AreEqual(384f, grid.GroundHeight(-5357.25f, 504.23f), 8f);
            Assert.AreEqual(384f, grid.GroundHeight(7295.88f, 4160.03f), 8f);
            Assert.IsTrue(grid.IsTraversable(-5357.25f, 504.23f));
            Assert.AreEqual(MapNavGrid.ZoneArena, grid.ZoneId(-5357.25f, 504.23f));
        }

        [Test]
        public void FuyukiHeightGridHasNoWalkableCracksOrDeepArenaDips()
        {
            var grid = fuyukiGrid;
            int nw = grid.Width, hw = grid.HeightWidth, hh = grid.HeightHeight;
            float hcell = grid.HeightCell, ox = grid.OriginX, oy = grid.OriginY;
            var flags = grid.Flags;
            var heights = grid.Heights;

            int walkableCracks = 0;
            int deepArenaDips = 0;
            for (int r = 2; r < hh - 2; r++)
            {
                for (int c = 2; c < hw - 2; c++)
                {
                    bool walkable = (flags[(r / 2) * nw + (c / 2)] & MapNavGrid.NavWalkable) != 0;
                    float h = heights[r * hw + c];
                    float hL = heights[r * hw + c - 1], hR = heights[r * hw + c + 1];
                    float hD = heights[(r - 1) * hw + c], hU = heights[(r + 1) * hw + c];

                    if (walkable)
                    {
                        bool crack = (MathF.Abs(hL - hR) < 12f && MathF.Abs(h - 0.5f * (hL + hR)) > 20f)
                                  || (MathF.Abs(hD - hU) < 12f && MathF.Abs(h - 0.5f * (hD + hU)) > 20f);
                        if (crack) walkableCracks++;
                    }

                    float wx = ox + (c + 0.5f) * hcell;
                    float wy = oy + (r + 0.5f) * hcell;
                    if (wx >= -6500f && wx <= 3500f && wy >= -1600f && wy <= 7200f)
                    {
                        bool deepDip = (MathF.Abs(hL - hR) < 12f && 0.5f * (hL + hR) - h > 50f)
                                    || (MathF.Abs(hD - hU) < 12f && 0.5f * (hD + hU) - h > 50f);
                        if (deepDip) deepArenaDips++;
                    }
                }
            }

            Assert.LessOrEqual(walkableCracks, 5, $"Expected <= 5 walkable 1-cell cracks, found {walkableCracks}.");
            Assert.AreEqual(0, deepArenaDips, $"Expected 0 deep 1-cell dips in Arena box, found {deepArenaDips}.");
            Assert.GreaterOrEqual(grid.GroundHeight(-1072f, -800f), 245f, "Stair_08a top seam at (-1072, -800) should stay flush with 256u.");
        }

        [Test]
        public void StampSightMask_MatchesExactReferenceAndCachesCellCenterHeights()
        {
            var grid = fuyukiGrid;
            int w = grid.Width, h = grid.Height;
            float ox = grid.OriginX, oy = grid.OriginY, cell = grid.Cell;
            var flags = grid.Flags;

            for (int r = 0; r < h; r++)
            {
                float wy = oy + (r + 0.5f) * cell;
                for (int c = 0; c < w; c++)
                {
                    float wx = ox + (c + 0.5f) * cell;
                    Assert.AreEqual(grid.GroundHeight(wx, wy), grid.CellCenterHeight(c, r), 1e-5f);
                }
            }

            System.Numerics.Vector2 treeSample = default;
            for (int r = 10; r < h - 10 && treeSample == default; r++)
                for (int c = 10; c < w - 10; c++)
                    if (grid.Zones[r * w + c] == MapNavGrid.ZoneArena && (flags[r * w + c] & MapNavGrid.NavTree) != 0)
                    {
                        treeSample = grid.CellCenter(c, r);
                        break;
                    }
            Assert.AreNotEqual(default(System.Numerics.Vector2), treeSample);

            var points = new[]
            {
                new System.Numerics.Vector2(0f, 2500f),                                             // Arena center bridge
                new System.Numerics.Vector2(-2400f, 1120f),                                         // Near dense buildings / alleys
                new System.Numerics.Vector2(-7200f, -800f),                                         // Near dense trees
                new System.Numerics.Vector2(-100f, -500f),                                          // River / cliff elevation transition
                new System.Numerics.Vector2(-1440f, 4000f),                                         // Mixed buildings + trees
                treeSample,                                                                         // Viewer inside a tree cell (3x3 exemption)
                new System.Numerics.Vector2(-1072f, -800f),                                         // Stair_08a ramp transition
                new System.Numerics.Vector2(-5357.25f, 504.23f),                                    // High-ground left spawn plateau
                new System.Numerics.Vector2(-2400f + 0.64f, 1120f + 63.36f),                        // Sub-cell near-corner offset
                new System.Numerics.Vector2(-2432f, 1088f),                                         // Exact grid-line boundary
                MapNavGrid.DuelArenaPillarCenters[0] + new System.Numerics.Vector2(-200f, 0f),      // Duel arena pillar shadow
                MapNavGrid.DuelLobby0Center,                                                        // Walled duel lobby
            };

            const float radius = 1800f;
            float radiusSq = radius * radius;
            var maskNoFeather = new byte[w * h];
            var maskFeathered = new byte[w * h];
            var expectedFeathered = new byte[w * h];

            foreach (var pt in points)
            {
                Array.Clear(maskNoFeather, 0, maskNoFeather.Length);
                grid.StampSightMask(pt, radius, maskNoFeather, featherUnits: 0f);

                int c0 = Math.Max(0, (int)MathF.Floor((pt.X - radius - ox) / cell));
                int c1 = Math.Min(w - 1, (int)MathF.Floor((pt.X + radius - ox) / cell));
                int r0 = Math.Max(0, (int)MathF.Floor((pt.Y - radius - oy) / cell));
                int r1 = Math.Min(h - 1, (int)MathF.Floor((pt.Y + radius - oy) / cell));

                int openTotal = 0, openMatch = 0, openLit = 0, openLeaks = 0;
                for (int r = r0; r <= r1; r++)
                {
                    for (int c = c0; c <= c1; c++)
                    {
                        int idx = r * w + c;
                        if ((flags[idx] & (MapNavGrid.NavSightBlocked | MapNavGrid.NavTree)) != 0) continue;
                        var center = grid.CellCenter(c, r);
                        bool inCircle = System.Numerics.Vector2.DistanceSquared(pt, center) <= radiusSq;
                        bool expectedLos = inCircle && grid.HasLineOfSight(pt, center);
                        bool actualLit = maskNoFeather[idx] == 255;
                        openTotal++;
                        if (actualLit == expectedLos) openMatch++;
                        else if (actualLit) openLeaks++;
                        if (actualLit) openLit++;
                    }
                }
                Assert.Greater(openLit, 50, $"Expected open visible cells from {pt}");
                Assert.AreEqual(0, openLeaks, $"Shadowcasting leaked into blocked open cell(s) from {pt}");
                double openParity = (double)openMatch / Math.Max(1, openTotal);
                Assert.GreaterOrEqual(openParity, 0.995, $"Open LoS parity too low from {pt}: {openMatch}/{openTotal} ({openParity:P2})");

                Array.Clear(maskFeathered, 0, maskFeathered.Length);
                Array.Clear(expectedFeathered, 0, expectedFeathered.Length);
                grid.StampSightMask(pt, radius, maskFeathered, featherUnits: 96f);
                StampReferenceSightMask(grid, pt, radius, expectedFeathered, featherUnits: 96f);

                int boxTotal = 0, boxExact = 0, featherLeaks = 0, valueDiffs = 0, outsideRadiusLit = 0;
                for (int r = 0; r < h; r++)
                {
                    int rowOff = r * w;
                    bool inRowBox = r >= r0 && r <= r1;
                    for (int c = 0; c < w; c++)
                    {
                        int idx = rowOff + c;
                        byte act = maskFeathered[idx];
                        byte exp = expectedFeathered[idx];
                        if (!inRowBox || c < c0 || c > c1)
                        {
                            if (act != 0) outsideRadiusLit++;
                            continue;
                        }
                        boxTotal++;
                        if (act == exp)
                        {
                            boxExact++;
                        }
                        else if (act > 0 && exp == 0)
                        {
                            featherLeaks++;
                        }
                        else if (act > 0 && exp > 0)
                        {
                            valueDiffs++;
                        }
                        if (act > 0 && System.Numerics.Vector2.DistanceSquared(pt, grid.CellCenter(c, r)) > radiusSq)
                            outsideRadiusLit++;
                    }
                }
                Assert.AreEqual(0, outsideRadiusLit, $"Shadowcasting stamped outside outer radius from {pt}");
                Assert.AreEqual(0, featherLeaks, $"Shadowcasting leaked past wall/tree/cliff from {pt}");
                Assert.AreEqual(0, valueDiffs, $"Feather alpha mismatch on mutually visible cells from {pt}");
                double boxParity = (double)boxExact / Math.Max(1, boxTotal);
                Assert.GreaterOrEqual(boxParity, 0.995, $"Feathered parity too low from {pt}: {boxExact}/{boxTotal} ({boxParity:P2})");
            }
        }

        [Test]
        public void StampSightMask_PreservesZoneIsolationLocalCropDirectionalAndDynamicTrees()
        {
            var grid = fuyukiGrid;
            int w = grid.Width, h = grid.Height;
            var mask = new byte[w * h];
            var refMask = new byte[w * h];

            // 1. Zone isolation: sight never leaks across zone boundaries/walls into another playable zone.
            var zoneChecks = new[]
            {
                ("DuelLobby0", MapNavGrid.DuelLobby0Center, MapNavGrid.ZoneDuelLobby0),
                ("DuelLobby0 wall", MapNavGrid.DuelLobby0Center + new System.Numerics.Vector2(MapNavGrid.DuelLobbyHalfSize - 96f, 0f), MapNavGrid.ZoneDuelLobby0),
                ("DuelLobby1", MapNavGrid.DuelLobby1Center, MapNavGrid.ZoneDuelLobby1),
                ("DuelArena", MapNavGrid.DuelArenaCenter, MapNavGrid.ZoneDuel),
                ("DuelArena edge", MapNavGrid.DuelArenaCenter + new System.Numerics.Vector2(-MapNavGrid.DuelArenaWalkRadiusX + 128f, 0f), MapNavGrid.ZoneDuel),
                ("SnowArena", MapNavGrid.SnowArenaCenter, MapNavGrid.ZoneSnow),
                ("Arena", new System.Numerics.Vector2(0f, 2500f), MapNavGrid.ZoneArena),
            };
            foreach (var (label, pos, expectedZone) in zoneChecks)
            {
                Array.Clear(mask, 0, mask.Length);
                grid.StampSightMask(pos, 1800f, mask, featherUnits: 96f);
                int foreignLit = 0;
                for (int i = 0; i < mask.Length; i++)
                {
                    if (mask[i] == 0) continue;
                    byte z = grid.Zones[i];
                    if (z != MapNavGrid.ZoneOutside && z != expectedZone) foreignLit++;
                }
                Assert.AreEqual(0, foreignLit, $"Vision from {label} leaked into a different playable zone.");
            }

            // 2. Cropped StampSightMaskLocal (viewer outside local rect) matches full-grid StampSightMask exactly.
            var cropPt = new System.Numerics.Vector2(-2400f, 1120f);
            Array.Clear(mask, 0, mask.Length);
            grid.StampSightMask(cropPt, 1800f, mask, featherUnits: 96f);
            grid.CellOf(cropPt.X, cropPt.Y, out int sc, out int sr);
            int cropC0 = sc + 6, cropR0 = sr + 4, cropW = 20, cropH = 18;
            var cropBuf = new byte[cropW * cropH];
            grid.StampSightMaskLocal(cropPt, VisionProfile.Circle(1800f), cropBuf, cropC0, cropR0, cropW, cropH, featherUnits: 96f);
            for (int lr = 0; lr < cropH; lr++)
                for (int lc = 0; lc < cropW; lc++)
                    Assert.AreEqual(mask[(cropR0 + lr) * w + (cropC0 + lc)], cropBuf[lr * cropW + lc],
                        $"Cropped local sight mismatch at local ({lc},{lr})");

            // 3. Directional obstructed sight across 4 non-cardinal angles (including aroundRadius == 0) matches reference with 0 leaks.
            for (int a = 0; a < 4; a++)
            {
                float ang = a * MathF.PI * 0.5f + 0.37f;
                var dir = new System.Numerics.Vector2(MathF.Cos(ang), MathF.Sin(ang));
                float around = a % 2 == 0 ? 500f : 0f;
                var profile = VisionProfile.Directional(around, 2200f, dir, cosInner: 0.85f, cosOuter: 0.6f, unobstructed: false);
                Array.Clear(mask, 0, mask.Length);
                Array.Clear(refMask, 0, refMask.Length);
                grid.StampSightMask(cropPt, in profile, mask, featherUnits: 96f);
                StampReferenceDirectionalMask(grid, cropPt, in profile, refMask, featherUnits: 96f);

                int compared = 0, exact = 0, leaks = 0, valDiffs = 0;
                for (int i = 0; i < mask.Length; i++)
                {
                    if (mask[i] == 0 && refMask[i] == 0) continue;
                    compared++;
                    if (mask[i] == refMask[i]) exact++;
                    else if (mask[i] > 0 && refMask[i] == 0) leaks++;
                    else if (mask[i] > 0 && refMask[i] > 0) valDiffs++;
                }
                Assert.Greater(compared, 40, $"Expected directional sight cells for angle {a}");
                Assert.AreEqual(0, leaks, $"Directional obstructed sight leaked for angle {a}");
                Assert.AreEqual(0, valDiffs, $"Directional feather mismatch for angle {a}");
                Assert.GreaterOrEqual((double)exact / compared, 0.995, $"Directional parity too low for angle {a}: {exact}/{compared}");
            }

            // 4. Dynamic prop tree knockdown updates GetDynamicSightStamp and opens shadowcast sight behind the tree.
            var overlay = grid.CreateDynamicOverlay();
            var displaced = new ulong[MapNavGrid.StaticPropMaskWords];
            bool verifiedTree = false;
            for (int i = 0; i < grid.PropCount; i++)
            {
                var p = grid.Props[i];
                if (p.Kind != MapPropKind.Tree) continue;
                var viewer = p.Position + new System.Numerics.Vector2(-192f, 0f);
                if (!overlay.IsTraversable(viewer.X, viewer.Y)) continue;

                Array.Clear(mask, 0, mask.Length);
                overlay.StampSightMask(viewer, 900f, mask, featherUnits: 96f);
                int stampBefore = overlay.GetDynamicSightStamp();

                displaced[i >> 6] |= 1UL << (i & 63);
                overlay.UnblockStaticPropFootprint(i, displaced);
                int stampAfter = overlay.GetDynamicSightStamp();
                if (stampAfter != stampBefore)
                {
                    Array.Clear(refMask, 0, refMask.Length);
                    overlay.StampSightMask(viewer, 900f, refMask, featherUnits: 96f);
                    int newlyLit = 0;
                    for (int k = 0; k < mask.Length; k++)
                        if (mask[k] == 0 && refMask[k] > 0) newlyLit++;
                    if (newlyLit > 5)
                    {
                        Assert.AreEqual(0, stampBefore);
                        Assert.AreNotEqual(0, stampAfter);
                        overlay.ResetDynamicOverlay();
                        Assert.AreEqual(0, overlay.GetDynamicSightStamp());
                        verifiedTree = true;
                        break;
                    }
                }
                overlay.ResetDynamicOverlay();
                Array.Clear(displaced, 0, displaced.Length);
            }
            Assert.IsTrue(verifiedTree, "Expected at least one dynamic tree prop whose removal opens new shadowcast cells.");
        }

        [Test]
        public void StampSightMask_ShadowcastingIsFasterThanPerCellDda()
        {
            var grid = fuyukiGrid;
            int w = grid.Width, h = grid.Height;
            var pts = new[]
            {
                new System.Numerics.Vector2(0f, 2500f),
                new System.Numerics.Vector2(-2400f, 1120f),
                new System.Numerics.Vector2(-7200f, -800f),
                new System.Numerics.Vector2(-100f, -500f),
                new System.Numerics.Vector2(-1440f, 4000f),
                MapNavGrid.DuelArenaPillarCenters[0] + new System.Numerics.Vector2(-200f, 0f),
            };
            const float radius = 1800f;
            var localBuf = new byte[64 * 64];
            var refMask = new byte[w * h];

            // Warmup JIT
            foreach (var p in pts)
            {
                int c0 = Math.Max(0, (int)MathF.Floor((p.X - radius - grid.OriginX) / grid.Cell));
                int c1 = Math.Min(w - 1, (int)MathF.Floor((p.X + radius - grid.OriginX) / grid.Cell));
                int r0 = Math.Max(0, (int)MathF.Floor((p.Y - radius - grid.OriginY) / grid.Cell));
                int r1 = Math.Min(h - 1, (int)MathF.Floor((p.Y + radius - grid.OriginY) / grid.Cell));
                int bw = c1 - c0 + 1, bh = r1 - r0 + 1;
                Array.Clear(localBuf, 0, bw * bh);
                grid.StampSightMaskLocal(p, VisionProfile.Circle(radius), localBuf, c0, r0, bw, bh, 96f);
                for (int r = r0; r <= r1; r++) Array.Clear(refMask, r * w + c0, bw);
                StampReferenceSightMask(grid, p, radius, refMask, 96f);
            }

            const int shadowIters = 20;
            var swShadow = Stopwatch.StartNew();
            for (int iter = 0; iter < shadowIters; iter++)
            {
                foreach (var p in pts)
                {
                    int c0 = Math.Max(0, (int)MathF.Floor((p.X - radius - grid.OriginX) / grid.Cell));
                    int c1 = Math.Min(w - 1, (int)MathF.Floor((p.X + radius - grid.OriginX) / grid.Cell));
                    int r0 = Math.Max(0, (int)MathF.Floor((p.Y - radius - grid.OriginY) / grid.Cell));
                    int r1 = Math.Min(h - 1, (int)MathF.Floor((p.Y + radius - grid.OriginY) / grid.Cell));
                    int bw = c1 - c0 + 1, bh = r1 - r0 + 1;
                    Array.Clear(localBuf, 0, bw * bh);
                    grid.StampSightMaskLocal(p, VisionProfile.Circle(radius), localBuf, c0, r0, bw, bh, 96f);
                }
            }
            swShadow.Stop();

            const int refIters = 5;
            var swRef = Stopwatch.StartNew();
            for (int iter = 0; iter < refIters; iter++)
            {
                foreach (var p in pts)
                {
                    int c0 = Math.Max(0, (int)MathF.Floor((p.X - radius - grid.OriginX) / grid.Cell));
                    int c1 = Math.Min(w - 1, (int)MathF.Floor((p.X + radius - grid.OriginX) / grid.Cell));
                    int r0 = Math.Max(0, (int)MathF.Floor((p.Y - radius - grid.OriginY) / grid.Cell));
                    int r1 = Math.Min(h - 1, (int)MathF.Floor((p.Y + radius - grid.OriginY) / grid.Cell));
                    int bw = c1 - c0 + 1;
                    for (int r = r0; r <= r1; r++) Array.Clear(refMask, r * w + c0, bw);
                    StampReferenceSightMask(grid, p, radius, refMask, 96f);
                }
            }
            swRef.Stop();

            double usShadow = swShadow.Elapsed.TotalMilliseconds * 1000.0 / (shadowIters * pts.Length);
            double usRef = swRef.Elapsed.TotalMilliseconds * 1000.0 / (refIters * pts.Length);
            double speedup = usRef / Math.Max(1e-3, usShadow);
            TestContext.WriteLine($"StampSightMask shadowcast={usShadow:F1} us/call vs per-cell DDA={usRef:F1} us/call ({speedup:F1}x)");
            Assert.Greater(speedup, 2.0, $"Expected shadowcasting >= 2x faster than per-cell DDA (got {usShadow:F1} us vs {usRef:F1} us)");
        }

        static void StampReferenceDirectionalMask(MapNavGrid grid, System.Numerics.Vector2 viewerPos, in VisionProfile vision, byte[] mask, float featherUnits)
        {
            var full = new byte[grid.Width * grid.Height];
            StampReferenceSightMask(grid, viewerPos, vision.MaxRadius, full, featherUnits: 0f);
            for (int r = 0; r < grid.Height; r++)
            {
                int rowOff = r * grid.Width;
                for (int c = 0; c < grid.Width; c++)
                {
                    int idx = rowOff + c;
                    if (full[idx] == 0) continue;
                    var center = grid.CellCenter(c, r);
                    float dx = center.X - viewerPos.X;
                    float dy = center.Y - viewerPos.Y;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    float effR = vision.RadiusForDelta(dx, dy, dist);
                    if (dist > effR) continue;
                    mask[idx] = (featherUnits <= 0f || dist <= effR - featherUnits)
                        ? (byte)255
                        : (byte)Math.Clamp((int)MathF.Round(255f * (effR - dist) / featherUnits), 0, 255);
                }
            }
        }

        static void StampReferenceSightMask(MapNavGrid grid, System.Numerics.Vector2 viewerPos, float radius, byte[] mask, float featherUnits)
        {
            grid.CellOf(viewerPos.X, viewerPos.Y, out int startCol, out int startRow);
            float viewerH = grid.GroundHeight(viewerPos.X, viewerPos.Y);
            var flags = grid.Flags;
            bool startInTree = (flags[startRow * grid.Width + startCol] & MapNavGrid.NavTree) != 0;
            float radiusSq = radius * radius;
            float innerR = featherUnits > 0f ? MathF.Max(0f, radius - featherUnits) : radius;
            float innerRSq = innerR * innerR;
            int c0 = Math.Max(0, (int)MathF.Floor((viewerPos.X - radius - grid.OriginX) / grid.Cell));
            int c1 = Math.Min(grid.Width - 1, (int)MathF.Floor((viewerPos.X + radius - grid.OriginX) / grid.Cell));
            int r0 = Math.Max(0, (int)MathF.Floor((viewerPos.Y - radius - grid.OriginY) / grid.Cell));
            int r1 = Math.Min(grid.Height - 1, (int)MathF.Floor((viewerPos.Y + radius - grid.OriginY) / grid.Cell));

            for (int endRow = r0; endRow <= r1; endRow++)
            {
                float cy = grid.OriginY + (endRow + 0.5f) * grid.Cell;
                float dy = cy - viewerPos.Y;
                for (int endCol = c0; endCol <= c1; endCol++)
                {
                    float cx = grid.OriginX + (endCol + 0.5f) * grid.Cell;
                    float dx = cx - viewerPos.X;
                    float distSq = dx * dx + dy * dy;
                    if (distSq > radiusSq) continue;
                    byte peakVal = (featherUnits <= 0f || distSq <= innerRSq)
                        ? (byte)255
                        : (byte)Math.Clamp((int)MathF.Round(255f * (radius - MathF.Sqrt(distSq)) / featherUnits), 0, 255);
                    int endIdx = endRow * grid.Width + endCol;
                    if (peakVal <= mask[endIdx]) continue;
                    float targetCellH = grid.GroundHeight(cx, cy);
                    bool closeMelee = distSq <= 150f * 150f && MathF.Abs(targetCellH - viewerH) <= MapNavGrid.CliffSightHeight;
                    if (!closeMelee && targetCellH > viewerH + MapNavGrid.CliffSightHeight) continue;
                    if (startCol == endCol && startRow == endRow) { mask[endIdx] = peakVal; continue; }

                    int col = startCol, row = startRow;
                    int stepX = endCol > col ? 1 : (endCol < col ? -1 : 0);
                    int stepY = endRow > row ? 1 : (endRow < row ? -1 : 0);
                    float tMaxX = stepX > 0 ? MathF.Max(0f, (grid.OriginX + (col + 1) * grid.Cell - viewerPos.X) / dx)
                        : (stepX < 0 ? MathF.Max(0f, (grid.OriginX + col * grid.Cell - viewerPos.X) / dx) : float.PositiveInfinity);
                    float tDeltaX = stepX != 0 ? MathF.Abs(grid.Cell / dx) : float.PositiveInfinity;
                    float tMaxY = stepY > 0 ? MathF.Max(0f, (grid.OriginY + (row + 1) * grid.Cell - viewerPos.Y) / dy)
                        : (stepY < 0 ? MathF.Max(0f, (grid.OriginY + row * grid.Cell - viewerPos.Y) / dy) : float.PositiveInfinity);
                    float tDeltaY = stepY != 0 ? MathF.Abs(grid.Cell / dy) : float.PositiveInfinity;

                    bool blocked = false;
                    while (col != endCol || row != endRow)
                    {
                        if (col != endCol && row != endRow && MathF.Abs(tMaxX - tMaxY) <= 1e-5f)
                        {
                            if (BlocksRef(col + stepX, row, closeMelee) && BlocksRef(col, row + stepY, closeMelee)) { blocked = true; break; }
                            col += stepX; row += stepY; tMaxX += tDeltaX; tMaxY += tDeltaY;
                        }
                        else if (col != endCol && (row == endRow || tMaxX <= tMaxY)) { col += stepX; tMaxX += tDeltaX; }
                        else { row += stepY; tMaxY += tDeltaY; }
                        if ((col != endCol || row != endRow) && BlocksRef(col, row, closeMelee)) { blocked = true; break; }
                    }
                    if (!blocked) mask[endIdx] = peakVal;
                }
            }

            bool BlocksRef(int c, int r, bool closeMelee)
            {
                int idx = r * grid.Width + c;
                if ((grid.Flags[idx] & MapNavGrid.NavSightBlocked) != 0) return true;
                if ((grid.Flags[idx] & MapNavGrid.NavTree) != 0 && !(startInTree && Math.Abs(c - startCol) <= 1 && Math.Abs(r - startRow) <= 1))
                    return true;
                return grid.GroundHeight(grid.OriginX + (c + 0.5f) * grid.Cell, grid.OriginY + (r + 0.5f) * grid.Cell) > viewerH + MapNavGrid.CliffSightHeight;
            }
        }

        [Test]
        public void ZoneMansion_TwoStoryNavigationSightAndSandboxTeleportWork()
        {
            var grid = fuyukiGrid;
            Assert.IsNotNull(grid.MansionSubGrid, "Expanded 115.2×79.4 m Tohno Mansion must host a dedicated MansionSubGrid.");
            Assert.AreEqual(180, grid.MansionSubGrid.Width);
            Assert.AreEqual(124, grid.MansionSubGrid.Height);

            var c = MapNavGrid.MansionCenter;

            // Key landmarks across both stories, all wings, forecourt & rear rose garden.
            var forecourt = c + new System.Numerics.Vector2(0f, -3000f);
            var foyer = MapNavGrid.MansionFoyerSpawn;
            var stairMid = c + new System.Numerics.Vector2(0f, 576f);
            var northLanding = c + new System.Numerics.Vector2(0f, 1280f);
            var westBalcony = c + new System.Numerics.Vector2(-1440f, 192f);
            var akihaSalon = c + new System.Numerics.Vector2(-3200f, 2300f);
            var akihaStudy = c + new System.Numerics.Vector2(-4800f, 2300f);
            var roseGarden = c + new System.Numerics.Vector2(0f, 2200f);
            var shikiBedroom = c + new System.Numerics.Vector2(4600f, 2300f);
            var eastLibrary = c + new System.Numerics.Vector2(4300f, -384f);
            var eastDining = c + new System.Numerics.Vector2(2200f, -384f);
            var kohakuTatami = c + new System.Numerics.Vector2(4736f, -2200f);
            var servantsHall = c + new System.Numerics.Vector2(2200f, -2816f);
            var swBallroom = c + new System.Numerics.Vector2(-3000f, -2816f);
            var westConservatory = c + new System.Numerics.Vector2(-4300f, -384f);
            var westParlor = c + new System.Numerics.Vector2(-2200f, -384f);

            var landmarks = new (string name, System.Numerics.Vector2 pos, float expectedH)[]
            {
                ("Forecourt", forecourt, MapNavGrid.MansionGroundHeight),
                ("Foyer", foyer, MapNavGrid.MansionGroundHeight),
                ("NorthLanding", northLanding, MapNavGrid.MansionUpperHeight),
                ("WestBalcony", westBalcony, MapNavGrid.MansionUpperHeight),
                ("AkihaSalon", akihaSalon, MapNavGrid.MansionUpperHeight),
                ("AkihaStudy", akihaStudy, MapNavGrid.MansionUpperHeight),
                ("RoseGarden", roseGarden, MapNavGrid.MansionGroundHeight),
                ("ShikiBedroom", shikiBedroom, MapNavGrid.MansionUpperHeight),
                ("EastLibrary", eastLibrary, MapNavGrid.MansionGroundHeight),
                ("EastDining", eastDining, MapNavGrid.MansionGroundHeight),
                ("KohakuTatami", kohakuTatami, MapNavGrid.MansionGroundHeight),
                ("ServantsHall", servantsHall, MapNavGrid.MansionGroundHeight),
                ("SWBallroom", swBallroom, MapNavGrid.MansionGroundHeight),
                ("WestConservatory", westConservatory, MapNavGrid.MansionGroundHeight),
                ("WestParlor", westParlor, MapNavGrid.MansionGroundHeight),
            };

            for (int i = 0; i < landmarks.Length; i++)
            {
                var lm = landmarks[i];
                Assert.AreEqual(MapNavGrid.ZoneMansion, grid.ZoneId(lm.pos.X, lm.pos.Y), lm.name + " zone");
                Assert.IsTrue(grid.IsTraversable(lm.pos.X, lm.pos.Y), lm.name + " traversable");
                Assert.AreEqual(lm.expectedH, grid.GroundHeight(lm.pos.X, lm.pos.Y), 1e-2f, lm.name + " elevation");
            }
            Assert.IsTrue(grid.IsTraversable(stairMid.X, stairMid.Y));
            Assert.AreEqual(416f, grid.GroundHeight(stairMid.X, stairMid.Y), 16f);

            // All 24 swinging double doors must be traversable on ZoneMansion at their exact floor elevation.
            Assert.AreEqual(24, MapNavGrid.MansionDoors.Length);
            for (int i = 0; i < MapNavGrid.MansionDoors.Length; i++)
            {
                var d = MapNavGrid.MansionDoors[i];
                float wx = c.X + d.LocalX;
                float wy = c.Y + d.LocalY;
                Assert.AreEqual(MapNavGrid.ZoneMansion, grid.ZoneId(wx, wy), $"Door {i} zone");
                Assert.IsTrue(grid.IsTraversable(wx, wy), $"Door {i} ({d.LocalX},{d.LocalY}) must be traversable.");
                Assert.AreEqual(d.ElevationY, grid.GroundHeight(wx, wy), 1e-2f, $"Door {i} elevation");
            }

            // Every walkable pair of orthogonal neighbors on MansionSubGrid must never have a step-height crack > MaxStepHeight.
            var sub = grid.MansionSubGrid;
            for (int r = 0; r < sub.Height; r++)
            {
                for (int col = 0; col < sub.Width; col++)
                {
                    float wx = sub.OriginX + (col + 0.5f) * sub.Cell;
                    float wy = sub.OriginY + (r + 0.5f) * sub.Cell;
                    if (!sub.IsTraversable(wx, wy)) continue;
                    float h = sub.GroundHeight(wx, wy);
                    if (col + 1 < sub.Width)
                    {
                        float nx = wx + sub.Cell;
                        if (sub.IsTraversable(nx, wy))
                            Assert.LessOrEqual(System.MathF.Abs(sub.GroundHeight(nx, wy) - h), MapNavGrid.MaxStepHeight + 1f,
                                $"Walkable height crack between col {col} and {col + 1} at row {r}");
                    }
                    if (r + 1 < sub.Height)
                    {
                        float ny = wy + sub.Cell;
                        if (sub.IsTraversable(wx, ny))
                            Assert.LessOrEqual(System.MathF.Abs(sub.GroundHeight(wx, ny) - h), MapNavGrid.MaxStepHeight + 1f,
                                $"Walkable height crack between row {r} and {r + 1} at col {col}");
                    }
                }
            }

            // Continuous A* grand tour across both stories, all 5 staircases, rose garden & swinging doors.
            var finder = new NavPathfinder();
            var path = new System.Collections.Generic.List<System.Numerics.Vector2>();
            var tour = new[]
            {
                forecourt, foyer, northLanding, akihaSalon, akihaStudy,
                roseGarden, shikiBedroom, eastLibrary, eastDining,
                kohakuTatami, servantsHall, swBallroom, westConservatory, westParlor, foyer,
            };
            for (int i = 0; i + 1 < tour.Length; i++)
            {
                Assert.IsTrue(finder.FindPath(grid, tour[i], tour[i + 1], path, out _),
                    $"Must pathfind leg {i}: {tour[i]} -> {tour[i + 1]}");
            }

            // Interior dividing walls & library bookcase stacks block sight; open doorways & grand archways preserve sight.
            Assert.IsFalse(grid.HasLineOfSight(c + new System.Numerics.Vector2(-2100f, -200f), c + new System.Numerics.Vector2(-800f, -200f)),
                "Solid interior wall between West Parlor and Foyer must block line of sight.");
            Assert.IsTrue(grid.HasLineOfSight(c + new System.Numerics.Vector2(-2100f, -1088f), c + new System.Numerics.Vector2(-800f, -1088f)),
                "Open West Grand Archway must preserve line of sight.");
            Assert.IsTrue(grid.HasLineOfSight(c + new System.Numerics.Vector2(0f, -2600f), c + new System.Numerics.Vector2(0f, -1700f)),
                "Open Main Grand Entrance doorway must preserve line of sight.");
            Assert.IsFalse(grid.HasLineOfSight(c + new System.Numerics.Vector2(4400f, -800f), c + new System.Numerics.Vector2(5300f, -800f)),
                "Tall Great Library freestanding bookcase stack must block line of sight.");
        }

        [Test]
        public void MansionGuideArrowPath_RoutesThroughDoorsAndStairsFromEveryWingToFoyerSafeZone()
        {
            var grid = fuyukiGrid;
            Assert.IsNotNull(grid.MansionSubGrid);
            var c = MapNavGrid.MansionCenter;
            var safeCenter = grid.NearestFree(c + TohnoMansionEventState.SafeZoneLocalPos, MapNavGrid.ZoneMansion);

            var finder = new NavPathfinder();
            var path = new System.Collections.Generic.List<System.Numerics.Vector2>(24);

            // North Rose Garden sits directly behind the solid North Grand Hall backdrop wall:
            // crow-flies points straight south (-Y) into a brick wall, while the path guide must route laterally to a garden door!
            var roseGarden = grid.NearestFree(c + new System.Numerics.Vector2(0f, 2800f), MapNavGrid.ZoneMansion);
            Assert.IsTrue(finder.TryComputeGuidePath(grid, roseGarden, safeCenter, path));
            var roseDir = NavPathfinder.SampleGuideDirection(grid, roseGarden, safeCenter, path);
            Assert.Greater(System.MathF.Abs(roseDir.X), 0.5f,
                $"Rose Garden guide arrow must route East/West toward a terrace door instead of south into the wall (dir={roseDir}).");
            Assert.IsTrue(grid.LineFree(roseGarden, roseGarden + roseDir * 220f),
                "Rose Garden guide arrow must point into unobstructed walkable space.");

            // Walking step-by-step following ONLY SampleGuideDirection from deep 2F/1F rooms must reach the Foyer Safe Zone!
            var deepStarts = new[]
            {
                roseGarden,
                grid.NearestFree(c + new System.Numerics.Vector2(-4800f, 2800f), MapNavGrid.ZoneMansion), // 2F Akiha's Study
                grid.NearestFree(c + new System.Numerics.Vector2(4800f, 2800f), MapNavGrid.ZoneMansion),  // 2F Shiki's Bedroom
                grid.NearestFree(c + new System.Numerics.Vector2(-1440f, -500f), MapNavGrid.ZoneMansion), // 2F West Mezzanine Balcony
                grid.NearestFree(c + new System.Numerics.Vector2(4800f, -2800f), MapNavGrid.ZoneMansion), // 1F Kohaku's Tatami
                grid.NearestFree(c + new System.Numerics.Vector2(-4600f, -2800f), MapNavGrid.ZoneMansion),// 1F SW Ballroom
            };

            for (int s = 0; s < deepStarts.Length; s++)
            {
                var pos = deepStarts[s];
                bool reached = false;
                for (int step = 0; step < 320; step++)
                {
                    if (System.Numerics.Vector2.Distance(pos, safeCenter) <= 180f)
                    {
                        reached = true;
                        break;
                    }
                    Assert.IsTrue(finder.TryComputeGuidePath(grid, pos, safeCenter, path),
                        $"Path guide failed at step {step} from start #{s} ({pos}).");
                    var dir = NavPathfinder.SampleGuideDirection(grid, pos, safeCenter, path);
                    var next = pos + dir * 48f;
                    Assert.IsTrue(grid.TraceSegment(pos, next, out var landed) || System.Numerics.Vector2.Distance(pos, landed) > 10f,
                        $"Guide arrow pushed into a wall at step {step} from start #{s} (pos={pos}, dir={dir}).");
                    pos = landed;
                }
                Assert.IsTrue(reached, $"Following Mansion fire guide arrow from start #{s} ({deepStarts[s]}) must reach SafeZoneCenter (ended at {pos}).");
            }
        }
    }
}
