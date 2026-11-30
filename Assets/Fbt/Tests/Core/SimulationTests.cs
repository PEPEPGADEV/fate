using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class SimulationTests
    {
        // Test ability: after the cast, damages and stuns enemies around the target point.
        sealed class Strike : Ability
        {
            public float Damage = 100f;
            public float Radius = 200f;
            public float StunDuration = 1f;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                foreach (var u in sim.Units.Where(u => u.IsAlive && Vector2.DistanceSquared(u.Position, target.Point) <= Radius * Radius).ToList())
                {
                    if (u.Team == caster.Team) continue;
                    sim.ApplyDamage(caster, u, Damage);
                    sim.ApplyModifier<StunModifier>(u, caster, StunDuration);
                }
            }
        }

        Simulation sim;

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        Unit Spawn(int team, float x = 0f, float speed = 300f) =>
            sim.Spawn(team, new Vector2(x, 0f), 1000f, speed);

        [Test]
        public void Step_AdvancesTick()
        {
            Run(3);
            Assert.AreEqual(3, sim.Tick);
        }

        [Test]
        public void Move_ReachesPointAtMoveSpeed()
        {
            var u = Spawn(0);
            sim.IssueMove(u, new Vector2(300f, 0f));

            Run(Ticks(0.5));
            Assert.AreEqual(150f, u.Position.X, 0.01f);
            Run(Ticks(0.5));
            Assert.AreEqual(300f, u.Position.X, 0.01f);
            Assert.IsNull(u.MoveTarget);
        }

        [Test]
        public void TimeScale_SlowsMovement()
        {
            var u = Spawn(0);
            u.TimeScale = 0.5f;
            sim.IssueMove(u, new Vector2(300f, 0f));

            Run(Ticks(1));
            Assert.AreEqual(150f, u.Position.X, 0.01f);
        }

        [Test]
        public void Cast_ExecutesAfterCastTime_AndStartsCooldown()
        {
            var caster = Spawn(0);
            var enemy = Spawn(1, 100f);
            var strike = caster.AddAbility(new Strike { CastTime = 0.5f, Cooldown = 3f });

            Assert.IsTrue(sim.IssueCast(caster, strike, CastTarget.At(enemy.Position)));
            Run(Ticks(0.5) - 1);
            Assert.AreEqual(1000f, enemy.Health);
            Assert.AreSame(strike, caster.Casting);

            Run(1);
            Assert.AreEqual(900f, enemy.Health);
            Assert.IsTrue(enemy.IsStunned);
            Assert.IsNull(caster.Casting);
            Assert.AreEqual(3f, strike.CooldownRemaining, 0.001f);
        }

        [Test]
        public void Cast_CancelsMoveAndBlocksMoveOrders()
        {
            var caster = Spawn(0);
            var strike = caster.AddAbility(new Strike { CastTime = 0.5f });
            sim.IssueMove(caster, new Vector2(300f, 0f));

            sim.IssueCast(caster, strike, CastTarget.At(Vector2.Zero));
            sim.IssueMove(caster, new Vector2(300f, 0f));
            Run(5);

            Assert.IsNull(caster.MoveTarget);
            Assert.AreEqual(0f, caster.Position.X);
        }

        [Test]
        public void Cast_RejectedOnCooldownOrWhileCasting()
        {
            var caster = Spawn(0);
            var strike = caster.AddAbility(new Strike { CastTime = 0.5f, Cooldown = 3f });
            var other = caster.AddAbility(new Strike { CastTime = 0.5f });

            Assert.IsTrue(sim.IssueCast(caster, strike, CastTarget.At(Vector2.Zero)));
            Assert.IsFalse(sim.IssueCast(caster, other, CastTarget.At(Vector2.Zero)));
            Run(Ticks(0.5));
            Assert.IsFalse(sim.IssueCast(caster, strike, CastTarget.At(Vector2.Zero)));
        }

        [Test]
        public void Cast_InterruptedByStun_NoEffect_ButFullCooldown()
        {
            var caster = Spawn(0);
            var enemy = Spawn(1, 100f);
            var strike = caster.AddAbility(new Strike { CastTime = 0.5f, Cooldown = 3f });

            sim.IssueCast(caster, strike, CastTarget.At(enemy.Position));
            Run(5);
            sim.ApplyModifier<StunModifier>(caster, enemy, 1f);
            Run(Ticks(1));

            Assert.IsNull(caster.Casting);
            Assert.AreEqual(1000f, enemy.Health);
            Assert.Greater(strike.CooldownRemaining, 0f);
        }

        [Test]
        public void TimeScale_SlowsCastTime()
        {
            var caster = Spawn(0);
            var enemy = Spawn(1, 100f);
            var strike = caster.AddAbility(new Strike { CastTime = 0.5f });
            caster.TimeScale = 0.5f;

            sim.IssueCast(caster, strike, CastTarget.At(enemy.Position));
            Run(Ticks(1) - 1);
            Assert.AreEqual(1000f, enemy.Health);
            Run(1);
            Assert.AreEqual(900f, enemy.Health);
        }

        [Test]
        public void Stun_BlocksMovement_ThenExpires()
        {
            var u = Spawn(0);
            sim.ApplyModifier<StunModifier>(u, null, 1f);
            sim.IssueMove(u, new Vector2(300f, 0f));

            Run(Ticks(1) - 1);
            Assert.IsTrue(u.IsStunned);
            Assert.AreEqual(0f, u.Position.X);
            Run(1);
            Assert.IsFalse(u.IsStunned);
        }

        [Test]
        public void Stun_RefreshKeepsLaterDeadline()
        {
            var u = Spawn(0);
            var stun = sim.ApplyModifier<StunModifier>(u, null, 2f);
            var again = sim.ApplyModifier<StunModifier>(u, null, 0.5f);

            Assert.AreSame(stun, again);
            Assert.AreEqual(2f, stun.Remaining);
            Assert.AreEqual(1, u.Modifiers.Count);
        }

        [Test]
        public void TimeScale_ChangeMidStun_DoesNotJump()
        {
            var u = Spawn(0);
            var stun = sim.ApplyModifier<StunModifier>(u, null, 1f);
            Run(Ticks(0.5));
            u.TimeScale = 0.5f;

            Assert.AreEqual(0.5f, stun.Remaining, 0.001f);
            Run(Ticks(1));
            Assert.IsFalse(u.IsStunned);
        }

        [Test]
        public void Damage_KillsAtZero_AndClearsState()
        {
            var u = Spawn(0);
            sim.ApplyModifier<StunModifier>(u, null, 5f);

            Assert.AreEqual(1000f, sim.ApplyDamage(null, u, 5000f));
            Assert.IsFalse(u.IsAlive);
            Assert.AreEqual(0, u.Modifiers.Count);
            Assert.AreEqual(0f, sim.ApplyDamage(null, u, 10f));
            Assert.IsNull(sim.ApplyModifier<StunModifier>(u, null, 1f));
        }

        [Test]
        public void TimeScale_RejectsNaN_ClampsToMinimum()
        {
            var u = Spawn(0);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => u.TimeScale = float.NaN);
            u.TimeScale = 0f;
            Assert.AreEqual(0.0001f, u.TimeScale);
        }
    }
}
