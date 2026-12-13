using System;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class BillyTests
    {
        [Test]
        public void G_DistanceScaling_WeakUpCloseFullAtSniperRange_AndMatchesEstimate()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(1000f, 0f), 8000f, 300f, Loadouts.Vespa);
            var g = BillyCombo.Of(billy);

            Assert.AreEqual(0.50f, g.DistanceDamageMultiplier(0f), 1e-4f);
            Assert.AreEqual(0.50f, g.DistanceDamageMultiplier(600f), 1e-4f);
            Assert.AreEqual(0.75f, g.DistanceDamageMultiplier(1200f), 1e-4f);
            Assert.AreEqual(1.00f, g.DistanceDamageMultiplier(1800f), 1e-4f);
            Assert.AreEqual(1.00f, g.DistanceDamageMultiplier(5000f), 1e-4f);

            Assert.IsTrue(sim.Apply(billy, Order.Cast(7, enemy.Position)));
            Run(sim, 0.70);
            Assert.AreEqual(BillyComboStage.Aiming, g.Stage);

            // 1. Point-blank (400 u <= 600 u): 50% damage, estimate matches dealt damage.
            enemy.Position = billy.Position + new Vector2(400f, 0f);
            float hpBeforeClose = enemy.Health;
            float closeHeadPitch = BillyCombo.HeadshotPitchTo(sim, billy, enemy);
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, closeHeadPitch)));
            var closeProj = sim.ProjectileOf(billy, g);
            Assert.IsNotNull(closeProj);
            float closeEstimate = g.EstimateProjectileHitDamage(sim, billy, closeProj, enemy);
            Run(sim, 0.10);
            float closeHeadDmg = hpBeforeClose - enemy.Health;
            Assert.AreEqual(closeEstimate, closeHeadDmg, 0.5f, "EstimateProjectileHitDamage must match close-range scaled damage.");
            Run(sim, 0.50);

            // 2. Mid range (1200 u): 75% damage (1.5x point-blank).
            enemy.Position = billy.Position + new Vector2(1200f, 0f);
            float hpBeforeMid = enemy.Health;
            float midHeadPitch = BillyCombo.HeadshotPitchTo(sim, billy, enemy);
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, midHeadPitch)));
            Run(sim, 0.14);
            float midHeadDmg = hpBeforeMid - enemy.Health;
            Assert.AreEqual(closeHeadDmg * 1.5f, midHeadDmg, 1.5f, "Mid-range (1200 u) shot must deal 75% (1.5x point-blank).");
            Run(sim, 0.50);

            // 3. Sniper range (2200 u >= 1800 u): 100% damage (2.0x point-blank).
            enemy.Position = billy.Position + new Vector2(2200f, 0f);
            float hpBeforeFar = enemy.Health;
            float farHeadPitch = BillyCombo.HeadshotPitchTo(sim, billy, enemy);
            Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, farHeadPitch)));
            var farProj = sim.ProjectileOf(billy, g);
            Assert.IsNotNull(farProj);
            float farEstimate = g.EstimateProjectileHitDamage(sim, billy, farProj, enemy);
            Run(sim, 0.22);
            float farHeadDmg = hpBeforeFar - enemy.Health;
            Assert.AreEqual(farEstimate, farHeadDmg, 0.5f, "EstimateProjectileHitDamage must match full-range sniper damage.");
            Assert.AreEqual(closeHeadDmg * 2.0f, farHeadDmg, 1.5f, "Sniper-range (>= 1800 u) shot must deal 2x point-blank damage.");
        }

        [Test]
        public void G_AntiPermastun_PointBlankNeverStunsOrOneShots_AndSniperStunLockoutRoundTripsSnapshot()
        {
            // Part A: 6 consecutive point-blank headshots NEVER stun and cannot one-shot a 2000 HP hero.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Vespa);
                var g = BillyCombo.Of(billy);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(7, enemy.Position)));
                Run(sim, 0.70);
                Assert.AreEqual(BillyComboStage.Aiming, g.Stage);

                // Place enemy right up close (450 u < StunMinRange 1000 u).
                enemy.Position = billy.Position + new Vector2(450f, 0f);
                float startHp = enemy.Health;
                for (int shot = 0; shot < g.MaxShots; shot++)
                {
                    float pitch = BillyCombo.HeadshotPitchTo(sim, billy, enemy);
                    Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, pitch)), $"Point-blank shot {shot + 1} must fire.");
                    int ticks = TestTime.Ticks(shot < g.MaxShots - 1 ? 0.58 : 0.20);
                    for (int t = 0; t < ticks; t++)
                    {
                        sim.Step();
                        Assert.IsFalse(enemy.IsStunned, $"Point-blank headshot {shot + 1} must never stun.");
                    }
                }
                float totalCloseHeadshotDmg = startHp - enemy.Health;
                Assert.IsTrue(enemy.IsAlive, "6 point-blank headshots must never 100-0 a full-HP hero.");
                Assert.Less(totalCloseHeadshotDmg, 850f, "6 point-blank headshots at base AGI must stay well below half HP.");
                Assert.Greater(totalCloseHeadshotDmg, 550f, "6 point-blank headshots should still deal meaningful damage.");
            }

            // Part B: At sniper distance (>= 1000 u), headshot #1 stuns briefly (0.35 s < 0.55 s CD),
            // per-target lockout (1.5 s) blocks headshot #2 stun across snapshot round-trip, and expires cleanly for headshot #3.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var enemy = sim.Spawn(1, new Vector2(1400f, 0f), 8000f, 300f, Loadouts.Vespa);
                var g = BillyCombo.Of(billy);

                Assert.IsTrue(sim.Apply(billy, Order.Cast(7, enemy.Position)));
                Run(sim, 0.70);
                Assert.AreEqual(BillyComboStage.Aiming, g.Stage);
                Assert.GreaterOrEqual(Vector2.Distance(billy.Position, enemy.Position), g.StunMinRange);

                // Shot 1 (headshot at ~1820 u): applies brief 0.35 s stun.
                float p1 = BillyCombo.HeadshotPitchTo(sim, billy, enemy);
                Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, p1)));
                Run(sim, 0.16);
                Assert.IsTrue(enemy.IsStunned, "Long-range headshot #1 must stun.");
                var stun1 = enemy.FindModifier<StunModifier>();
                Assert.IsNotNull(stun1);
                Assert.LessOrEqual(stun1.Remaining, g.HeadshotStun + 0.01f);

                // Before shot 2 is even off cooldown (0.55 s), enemy MUST already be free (zero permastun!).
                Run(sim, 0.42);
                Assert.IsFalse(enemy.IsStunned, "Enemy must be unstunned before the next shot cooldown finishes.");

                // Snapshot while per-target stun lockout is active, restore into mirror, then fire headshot #2 on both.
                byte[] snap = Snapshot(sim);
                var mirror = new Simulation();
                Restore(mirror, snap);
                var mirrorBilly = mirror.GetUnit(billy.Id);
                var mirrorEnemy = mirror.GetUnit(enemy.Id);

                float p2 = BillyCombo.HeadshotPitchTo(sim, billy, enemy);
                Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, p2)));
                Assert.IsTrue(mirror.Apply(mirrorBilly, Order.CastLine(0, mirrorEnemy.Position, p2)));
                Run(sim, 0.16);
                Run(mirror, 0.16);
                Assert.IsFalse(enemy.IsStunned, "Headshot #2 during 1.5 s per-target stun lockout must NOT stun.");
                Assert.IsFalse(mirrorEnemy.IsStunned, "Restored snapshot must preserve per-target stun lockout.");

                // After 1.5 s lockout expires (total > 1.6 s since shot 1 hit), headshot #3 stuns again.
                Run(sim, 1.10);
                float p3 = BillyCombo.HeadshotPitchTo(sim, billy, enemy);
                Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, enemy.Position, p3)));
                Run(sim, 0.16);
                Assert.IsTrue(enemy.IsStunned, "Headshot #3 after 1.5 s lockout expires must stun again.");
            }
        }
    }
}
