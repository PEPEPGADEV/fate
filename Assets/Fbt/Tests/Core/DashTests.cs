using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class DashTests
    {
        Simulation sim;

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        Unit Hero(int team = 0, float x = 0f) => sim.Spawn(team, new Vector2(x, 0f), 1000f, 300f, Loadouts.Proto);

        [Test]
        public void Dash_MovesAtSpeed_CappedAtRange()
        {
            var u = Hero();
            Assert.IsTrue(sim.Apply(u, Order.Cast(0, new Vector2(5000f, 0f))));

            // 600 units at 1200 per second: half a second.
            Run(Ticks(0.5) - 1);
            Assert.IsNotNull(u.Dash);
            Assert.AreEqual(600f - PerTick(1200f), u.Position.X, 0.01f);
            Run(1);
            Assert.IsNull(u.Dash);
            Assert.AreEqual(600f, u.Position.X, 0.01f);
        }

        [Test]
        public void Dash_HitsEachEnemyOnce_IgnoresAllies()
        {
            var u = Hero();
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 1000f, 0f);
            var ally = sim.Spawn(0, new Vector2(300f, 0f), 1000f, 0f);

            sim.Apply(u, Order.Cast(0, new Vector2(600f, 0f)));
            Run(Ticks(0.7));

            Assert.AreEqual(900f, enemy.Health);
            Assert.AreEqual(1000f, ally.Health);
        }

        [Test]
        public void Dash_StoppedByStun()
        {
            var u = Hero();
            sim.Apply(u, Order.Cast(0, new Vector2(600f, 0f)));
            Run(5);
            sim.ApplyModifier<StunModifier>(u, null, 1f);
            Run(1);

            Assert.IsNull(u.Dash);
            Assert.AreEqual(5 * PerTick(1200f), u.Position.X, 0.01f);
        }

        [Test]
        public void Dash_BuffersOrdersUntilDashCompletes()
        {
            var u = Hero();
            sim.Apply(u, Order.Cast(0, new Vector2(600f, 0f)));

            Assert.IsTrue(sim.Apply(u, Order.Move(new Vector2(-300f, 0f))));
            Assert.IsNull(u.MoveTarget, "dash must not move immediately while active");
            Assert.AreEqual(1, u.BufferedOrderCount);
            Assert.IsTrue(sim.Apply(u, Order.Cast(0, new Vector2(600f, 0f))));
            Assert.AreEqual(2, u.BufferedOrderCount);
        }

        [Test]
        public void Order_RejectsBadInput()
        {
            var u = Hero();
            Assert.IsFalse(sim.Apply(u, Order.Move(new Vector2(float.NaN, 0f))));
            Assert.IsFalse(sim.Apply(u, Order.Cast(5, Vector2.Zero)));
            Assert.IsFalse(sim.Apply(u, Order.None));
        }

        [Test]
        public void Mirror_NeverAppliesDamageOrModifiers()
        {
            var mirror = new Simulation(isAuthority: false);
            var u = mirror.Spawn(0, Vector2.Zero, 1000f, 300f);

            Assert.AreEqual(0f, mirror.ApplyDamage(null, u, 100f));
            Assert.IsNull(mirror.ApplyModifier<StunModifier>(u, null, 1f));
            Assert.AreEqual(1000f, u.Health);
        }
    }
}
