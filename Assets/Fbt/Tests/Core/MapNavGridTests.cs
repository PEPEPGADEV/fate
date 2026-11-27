using System.IO;
using Fbt.Core;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.Core.Tests
{
    public class MapNavGridTests
    {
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
            var asset = Resources.Load<TextAsset>("Maps/fuyuki.nav");
            Assert.IsNotNull(asset, "Missing Assets/Data/Resources/Maps/fuyuki.nav.bytes");

            var grid = new MapNavGrid();
            Assert.IsTrue(grid.TryLoadBytes(asset.bytes, out var err), err);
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
    }
}
