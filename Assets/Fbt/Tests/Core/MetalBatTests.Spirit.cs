using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class MetalBatTests
    {
        [Test]
        public void FightingSpirit_GainedOnlyOnSkillHits_NeverOnWhiffOrEmptyPropLaunches()
        {
            var props = new[]
            {
                new MapPropDef(0, MapPropKind.TrashBin, new Vector2(120f, 0f), 0f, 0f, 46f, 46f, 46f, 92f),
                new MapPropDef(1, MapPropKind.Hydrant, new Vector2(170f, 20f), 0f, 0f, 42f, 42f, 42f, 88f),
                new MapPropDef(2, MapPropKind.Bench, new Vector2(210f, -20f), 0f, 0f, 64f, 80f, 32f, 78f),
                new MapPropDef(3, MapPropKind.Cone, new Vector2(-130f, 0f), 0f, 0f, 36f, 36f, 36f, 72f),
            };
            var sim = new Simulation { Nav = CreateFlatGridWithProps(props) };
            var mb = sim.Spawn(0, Vector2.Zero, 2300f, 315f, Loadouts.MetalBat);
            var enemy = sim.Spawn(1, new Vector2(-1200f, 1200f), 3000f, 315f, Loadouts.Ikki);
            var d = MetalBatD.Of(mb);

            // 1. Whiffing W + Q (bats airborne W prop into empty space) and Q on static street prop -> 0 Spirit!
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(200f, 0f))));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 1.35);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "W + Q launching airborne prop into empty space must grant 0 Spirit.");
            Assert.AreEqual(0f, d.RoundSpiritGained, 1e-4f);

            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 1.35);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "Q launching a street prop into empty space must grant 0 Spirit.");

            // 2. Whiffing E dash through street props -> 0 Spirit!
            mb.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(2, new Vector2(800f, 0f))));
            Run(sim, 1.35);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "E dashing through street props without hitting enemies must grant 0 Spirit.");

            // 3. Whiffing R slam (launching nearby props + popping 3 airborne props) -> 0 Spirit!
            mb.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(5, new Vector2(-300f, 0f))));
            Run(sim, 1.50);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "R slamming empty ground and launching props must grant 0 Spirit.");

            // 4. Whiffing F spin over own launched prop projectile -> 0 Spirit!
            mb.Position = Vector2.Zero;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, new Vector2(150f, 0f))));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(400f, 0f))));
            Run(sim, 0.30);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(4, Vector2.Zero)));
            Run(sim, 2.80);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "F spinning and batting own projectiles with no enemy hit must grant 0 Spirit.");

            // 5. Whiffing G rampage completely out of enemy range -> 0 Spirit!
            mb.Position = Vector2.Zero;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(6, Vector2.Zero)));
            Run(sim, 7.80);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "G rampage missing all enemies must grant 0 Spirit.");

            // 6. Hitting an enemy Ward with Q -> 0 Spirit!
            var ward = sim.Spawn(1, new Vector2(140f, 0f), 200f, 0f, Loadouts.WardObserver);
            ward.Kind = UnitKind.Ward;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, ward.Position)));
            Run(sim, 0.34);
            Assert.AreEqual(0f, d.Spirit, 1e-4f, "Hitting an enemy ward must grant 0 Spirit.");

            // 7. Hitting an enemy Hero directly with Q -> grants SpiritOnAbilityHit (4) + SpiritOnHit (6) = 10!
            mb.Position = new Vector2(-600f, 0f);
            enemy.Position = new Vector2(-600f, -160f);
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.34);
            Assert.AreEqual(d.SpiritOnAbilityHit + MetalBatQ.Of(mb).SpiritOnHit, d.Spirit, 0.5f,
                "Hitting an enemy hero with Q must grant Fighting Spirit.");

            // 8. Launching a W prop that actually HITS an enemy hero -> grants SpiritOnAbilityHit (4) + SpiritOnBat (8) = 12!
            d.Spirit = 0f;
            mb.Position = new Vector2(-600f, 0f);
            enemy.Knockback = null;
            enemy.Position = new Vector2(-600f, -360f);
            enemy.Health = 3000f;
            MetalBatW.Of(mb).RefillCharges(mb);
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(1, enemy.Position)));
            Run(sim, 0.25);
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, enemy.Position)));
            Run(sim, 0.65);
            Assert.AreEqual(d.SpiritOnAbilityHit + d.SpiritOnBat, d.Spirit, 0.5f,
                "A launched prop that hits an enemy hero must grant Fighting Spirit.");

            // 9. Batting an ENEMY projectile grants SpiritOnBat (8); re-batting that same now-allied projectile grants 0!
            d.Spirit = 0f;
            mb.Position = new Vector2(-600f, 0f);
            enemy.Position = new Vector2(-1200f, 1200f);
            var enemyProj = sim.LaunchProjectile(enemy, null, new Vector2(-1f, 0f), 900f, 1200f, 2.5f,
                ProjectileParams.Linear(radius: 44f, level: 1, destroyOnHit: true), origin: new Vector2(-460f, 0f));
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(-200f, 0f))));
            Run(sim, 0.34);
            Assert.AreEqual(0, enemyProj.Team, "Q must bat the enemy projectile.");
            Assert.AreEqual(d.SpiritOnBat, d.Spirit, 0.5f, "Batting an enemy projectile must grant SpiritOnBat.");

            // Re-batting the same projectile (now on Metal Bat's team!) must NOT grant additional Spirit.
            float spiritAfterEnemyBat = d.Spirit;
            enemyProj.Position = new Vector2(-480f, 0f);
            enemyProj.From = enemyProj.Position;
            MetalBatQ.Of(mb).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(mb, Order.Cast(0, new Vector2(-200f, 0f))));
            Run(sim, 0.34);
            Assert.AreEqual(spiritAfterEnemyBat, d.Spirit, 0.5f, "Re-batting an own/already-parried projectile must grant 0 extra Spirit.");
        }
    }
}
