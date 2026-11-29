using System;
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
        public void LoadFuyukiNav()
        {
            var asset = Resources.Load<TextAsset>("Maps/fuyuki.nav");
            Assert.IsNotNull(asset, "Missing Assets/Data/Resources/Maps/fuyuki.nav.bytes");
            fuyukiGrid = new MapNavGrid();
            Assert.IsTrue(fuyukiGrid.TryLoadBytes(asset.bytes, out var err), err);
        }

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
            Assert.AreEqual(308, grid.Height);
            Assert.AreEqual(610, grid.HeightWidth);
            Assert.AreEqual(616, grid.HeightHeight);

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
                new System.Numerics.Vector2(0f, 2500f),       // Arena center bridge
                new System.Numerics.Vector2(-2400f, 1120f),   // Near dense buildings
                new System.Numerics.Vector2(-7200f, -800f),   // Near dense trees
                new System.Numerics.Vector2(-100f, -500f),    // River / cliff elevation transition
                new System.Numerics.Vector2(-1440f, 4000f),   // Mixed buildings + trees
                treeSample,                                   // Viewer inside a tree cell (3x3 exemption)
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

                int openLit = 0, openBlocked = 0;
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
                        Assert.AreEqual(expectedLos, actualLit, $"Mismatch at cell ({c},{r}) from {pt}");
                        if (actualLit) openLit++;
                        else if (inCircle) openBlocked++;
                    }
                }
                Assert.Greater(openLit, 50, $"Expected open visible cells from {pt}");

                Array.Clear(maskFeathered, 0, maskFeathered.Length);
                Array.Clear(expectedFeathered, 0, expectedFeathered.Length);
                grid.StampSightMask(pt, radius, maskFeathered, featherUnits: 96f);
                StampReferenceSightMask(grid, pt, radius, expectedFeathered, featherUnits: 96f);
                CollectionAssert.AreEqual(expectedFeathered, maskFeathered, $"Feathered mask mismatch from {pt}");
            }
        }

        static void StampReferenceSightMask(MapNavGrid grid, System.Numerics.Vector2 viewerPos, float radius, byte[] mask, float featherUnits)
        {
            grid.CellOf(viewerPos.X, viewerPos.Y, out int startCol, out int startRow);
            float viewerH = grid.GroundHeight(viewerPos.X, viewerPos.Y);
            var flags = grid.Flags;
            bool startInTree = (flags[startRow * grid.Width + startCol] & MapNavGrid.NavTree) != 0;
            float radiusSq = radius * radius;
            float innerR = MathF.Max(0f, radius - featherUnits);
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
                    byte peakVal = distSq <= innerRSq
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
                if (closeMelee) return false;
                if ((grid.Flags[idx] & MapNavGrid.NavTree) != 0 && !(startInTree && Math.Abs(c - startCol) <= 1 && Math.Abs(r - startRow) <= 1))
                    return true;
                return grid.GroundHeight(grid.OriginX + (c + 0.5f) * grid.Cell, grid.OriginY + (r + 0.5f) * grid.Cell) > viewerH + MapNavGrid.CliffSightHeight;
            }
        }
    }
}
