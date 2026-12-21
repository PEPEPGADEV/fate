using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>The series on one key: F and R.</summary>
    public sealed partial class ValencinaTests
    {
        // ---- Blast a Hole ----

        ValencinaF Blast => ValencinaF.Of(v);

        [Test]
        public void F_TwoShotsStopAtTheTargetAndPushIt_ThenTheFinishPassesThrough_WithABurst()
        {
            enemy.Position = new Vector2(600f, 0f);
            Press(F);
            Until(() => Blast.RecastRemaining > 0f);
            Assert.AreEqual(600f - 110f - Simulation.HullRadius, v.Position.X, 1f, "The rapier stays in the target.");
            Assert.AreEqual(1, BurnModifier.Of(enemy).Stacks, "A shot fires outside the zone too.");
            Assert.AreEqual(1, TremorModifier.Of(enemy).Stacks);
            Run(0.2);
            Assert.AreEqual(750f, enemy.Position.X, 1f, "Pushed ahead.");

            PressGolden(F, enemy.Position);
            Until(() => v.Dash != null);
            Assert.AreEqual(2, v.Dash.Params.Level, "Golden in the zone.");
            Until(() => Blast.NextStrike == 3);
            Assert.AreEqual(2, BurnModifier.Of(enemy).Stacks, "Gold and the shot are one shot.");
            Assert.AreEqual(750f - 110f - Simulation.HullRadius, v.Position.X, 1f);
            Run(0.2);
            Assert.AreEqual(900f, enemy.Position.X, 1f);

            float health = enemy.Health;
            PressGolden(F, enemy.Position);
            Until(() => enemy.IsStunned);
            Assert.Less(enemy.Health, health);
            Assert.IsNull(TremorModifier.Of(enemy));
            Until(() => v.Dash == null);
            Assert.AreEqual(3, BurnModifier.Of(enemy).Stacks, "The saber fires nothing, its gold does.");
            Assert.AreEqual(5, d.Future, "One for the first strike, two for each golden one.");
            Assert.Greater(v.Position.X, enemy.Position.X);
            Assert.IsFalse(Blast.HasSnapshotState);
            Assert.Greater(Blast.CooldownRemaining, 5f);
        }

        [Test]
        public void F_ThatMeetsNobody_GoesOnAfterTheFirstThrust()
        {
            enemy.Position = new Vector2(0f, 900f);
            Press(F);
            Until(() => v.Dash != null);
            Until(() => v.Dash == null);
            Assert.AreEqual(800f, v.Position.X, 1f);
            Assert.Greater(Blast.RecastRemaining, 0f, "The series stays open.");
            Assert.AreEqual(2, Blast.NextStrike);
            Assert.AreEqual(0f, v.LockRemaining, "No stance for an empty thrust.");
        }

        [Test]
        public void F_IsPredictedThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(500f, 0f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(F, East));
            LinkGolden(link, F, East);
            LinkGolden(link, F, East);
            link.Idle(Ticks(1.5));
            Assert.Less(link.MaxCorrection, 0.01f);

            Assert.AreEqual(0, ValencinaF.Of(link.Client.OwnUnit).NextStrike);
            Assert.Greater(link.ServerUnit.Position.X, 800f, "All three strikes ran.");
        }

        // ---- Elefante ----

        ValencinaR Elefante => ValencinaR.Of(v);

        [Test]
        public void R_ThreeLungesDriveTheTarget_TheFourthPassesThrough_WithADoubleBurst_AndAStance()
        {
            enemy.Position = new Vector2(500f, 0f);
            float health = enemy.Health;
            Press(R);
            for (int strike = 2; strike <= 4; strike++)
            {
                Until(() => Elefante.NextStrike == strike);
                Assert.Less(enemy.Health, health, $"strike {strike - 1}");
                Assert.AreEqual(strike - 1, BurnModifier.Of(enemy).Stacks, "Every lunge fires.");
                Assert.AreEqual(strike - 1, TremorModifier.Of(enemy).Stacks);
                Run(0.2);
                Assert.AreEqual(500f + 150f * (strike - 1), enemy.Position.X, 1f, "Driven ahead.");
                health = enemy.Health;
                PressGolden(R, enemy.Position);
                Until(() => v.Dash != null);
            }
            float stunned = 0f;
            while (v.Dash != null)
            {
                sim.Step();
                if (enemy.IsStunned) stunned += Simulation.TickDt;
            }
            Assert.Less(enemy.Health, health);
            Assert.AreEqual(4, BurnModifier.Of(enemy).Stacks);
            Assert.IsTrue(enemy.IsStunned);
            Assert.Greater(v.Position.X, enemy.Position.X);
            Assert.IsFalse(Elefante.HasSnapshotState);
            Assert.AreEqual(0.35f, v.LockRemaining, 0.02f, "The low stance can be punished.");
            for (int i = 0; i < Ticks(2); i++)
            {
                sim.Step();
                if (enemy.IsStunned) stunned += Simulation.TickDt;
            }
            Assert.AreEqual(0.8f, stunned, 0.1f, "Two bursts of two stacks.");
        }

        [Test]
        public void R_GoesOnWithoutATarget_AndClosesWithTheWindow()
        {
            enemy.Position = new Vector2(0f, 2000f);
            Press(R);
            Until(() => Elefante.NextStrike == 2);
            Assert.AreEqual(600f, v.Position.X, 1f);
            PressGolden(R);
            Until(() => Elefante.NextStrike == 3);
            Run(0.7);
            Assert.AreEqual(0, Elefante.NextStrike);
            Assert.Greater(Elefante.CooldownRemaining, 10f);
        }

        [Test]
        public void R_IsNotBrokenByAStun_NeitherInALungeNorInALaterWindup()
        {
            enemy.Position = new Vector2(0f, 2000f);
            Press(R);
            Until(() => v.Dash != null);
            sim.ApplyModifier<StunModifier>(v, enemy, 0.1f);
            Until(() => Elefante.NextStrike == 2);
            Assert.AreEqual(600f, v.Position.X, 1f, "The whole lunge.");
            Until(() => !v.IsStunned);
            Press(R);
            Until(() => v.Casting != null);
            sim.ApplyModifier<StunModifier>(v, enemy, 0.1f);
            Until(() => v.Dash != null);
            Assert.IsTrue(v.IsAlive);
        }

        [Test]
        public void R_IsPredictedThroughDelay()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Valencina, remoteAt: new Vector2(500f, 0f));
            link.Idle(Ticks(0.5));
            link.Tick(Order.Cast(R, East));
            for (int i = 0; i < 3; i++) LinkGolden(link, R, East);
            link.Idle(Ticks(2));
            Assert.Less(link.MaxCorrection, 0.01f);

            Assert.AreEqual(0, ValencinaR.Of(link.Client.OwnUnit).NextStrike);
        }
    }
}
