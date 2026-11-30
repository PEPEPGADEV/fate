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
    }
}
