using Fbt.Core;
using Fbt.Core.Tests;
using Fbt.Net;
using NUnit.Framework;
using UnityEngine;
using Num = System.Numerics;

namespace Fbt.View.Tests
{
    public sealed class MapPingTests
    {
        [OneTimeSetUp]
        public static void LoadData() => TestData.EnsureNpcLoaded();

        [Test]
        public void RateLimiter_AllowsBurstOfFour_EnforcesMinInterval_AndRefillsOverTime()
        {
            var limiter = new MapPingRateLimiter();
            double t = 10.0;

            // Burst of 4 spaced past MinIntervalSeconds succeeds.
            Assert.IsTrue(limiter.TryConsume(t));
            Assert.IsFalse(limiter.TryConsume(t + 0.05), "Must reject pings faster than MinIntervalSeconds.");
            Assert.IsTrue(limiter.TryConsume(t + 0.20));
            Assert.IsTrue(limiter.TryConsume(t + 0.40));
            Assert.IsTrue(limiter.TryConsume(t + 0.60));

            // 5th ping immediately after exhausting 4-token burst is rejected (0.8 tokens left).
            Assert.IsFalse(limiter.TryConsume(t + 0.80));

            // After +0.35s of refill (1.15 tokens), 1 ping succeeds (leaving 0.15 tokens) and the next is rejected.
            Assert.IsTrue(limiter.TryConsume(t + 1.15));
            Assert.IsFalse(limiter.TryConsume(t + 1.35));

            // Reset restores full burst.
            limiter.Reset();
            Assert.IsTrue(limiter.TryConsume(t + 1.40));
        }

        [Test]
        public void SanitizePingTarget_AllowsVisibleAndAllies_StripsFoggedAndHiddenEnemies()
        {
            var nav = MapNavGrid.Create(
                100, 20, 64f, 0f, 0f,
                200, 40, 32f,
                new byte[100 * 20], new byte[100 * 20], new float[200 * 40]);
            var sim = new Simulation(isAuthority: true, nav: nav);
            var sender = sim.Spawn(0, nav.CellCenter(10, 10), 2000f, 300f, Loadouts.Ikki);
            var ally = sim.Spawn(0, nav.CellCenter(30, 10), 2000f, 300f, Loadouts.Zenitsu);
            var nearEnemy = sim.Spawn(1, nav.CellCenter(13, 10), 2000f, 300f, Loadouts.Vespa);
            var farEnemy = sim.Spawn(1, nav.CellCenter(85, 10), 2000f, 300f, Loadouts.Billy);

            // Ally is always valid regardless of distance.
            Assert.AreEqual(ally.Id, GameNet.SanitizePingTarget(sim, sender, ally.Id));

            // Visible nearby enemy is allowed.
            Assert.IsTrue(sim.IsVisibleTo(nearEnemy, sender));
            Assert.AreEqual(nearEnemy.Id, GameNet.SanitizePingTarget(sim, sender, nearEnemy.Id));

            // Far fogged enemy is stripped to -1 (no fog-of-war leak).
            Assert.IsFalse(sim.IsVisibleTo(farEnemy, sender));
            Assert.AreEqual(-1, GameNet.SanitizePingTarget(sim, sender, farEnemy.Id));

            // Hidden enemy is stripped to -1 even if nearby.
            var vanish = sim.ApplyModifier<VanishStepModifier>(nearEnemy, nearEnemy, 3f);
            vanish.Hidden = true;
            Assert.IsTrue(nearEnemy.IsHiddenFromMap);
            Assert.AreEqual(-1, GameNet.SanitizePingTarget(sim, sender, nearEnemy.Id));
        }

        [Test]
        public void ResolveWheelDirection_MapsCenterAndFourCardinals()
        {
            Assert.AreEqual(MapPingKind.Normal, MapPingController.ResolveWheelDirection(Vector2.zero));
            Assert.AreEqual(MapPingKind.Normal, MapPingController.ResolveWheelDirection(new Vector2(10f, -10f)));

            // UI Toolkit panel Y increases downward: negative Y = Up (Danger), positive Y = Down (Assist).
            Assert.AreEqual(MapPingKind.Danger, MapPingController.ResolveWheelDirection(new Vector2(5f, -60f)));
            Assert.AreEqual(MapPingKind.OnMyWay, MapPingController.ResolveWheelDirection(new Vector2(65f, 8f)));
            Assert.AreEqual(MapPingKind.Assist, MapPingController.ResolveWheelDirection(new Vector2(-4f, 58f)));
            Assert.AreEqual(MapPingKind.Missing, MapPingController.ResolveWheelDirection(new Vector2(-72f, -6f)));
        }
    }
}
