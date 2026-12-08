using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuRTests
    {
        Simulation sim;
        Unit caster;
        ZenitsuR R => ZenitsuR.Of(caster);
        static readonly Vector2 East = new Vector2(3000f, 0f);

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            caster = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
        }

        Unit Enemy(float x) => sim.Spawn(1, new Vector2(x, 0f), 2000f, 350f, Loadouts.Zenitsu);
        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void Start(double charge)
        {
            Assert.IsTrue(sim.Apply(caster, Order.Cast(7, East)));
            Run(charge);
            if (caster.Casting != null) Assert.IsTrue(sim.Apply(caster, Order.Cast(7, -East)));
        }
        void Until(ThunderLaunchStage stage)
        {
            for (int i = Ticks(5); i > 0 && R.Stage != stage; i--) sim.Step();
            Assert.AreEqual(stage, R.Stage);
        }

        [Test]
        public void PartialR_UsesQDamageMarksAndLockedAim_WithoutKnockup()
        {
            var first = Enemy(350f); var second = Enemy(750f);
            Start(1.6);
            Assert.AreEqual(1526.6777f, caster.Dash.Speed, 0.05f);
            Assert.AreEqual(1, caster.Dash.Params.Level);
            Assert.IsFalse(caster.IsDirectOnly);
            Until(ThunderLaunchStage.None);
            Assert.AreEqual(1938f, first.Health, 0.05f);
            Assert.AreEqual(first.Health, second.Health);
            Assert.AreEqual(new Vector2(1200f, 0f), caster.Position);
            Assert.IsTrue(ZenitsuD.Of(caster).Finishing);
            Assert.AreEqual(0f, R.AirRemaining);
            Run(0.6);
            Assert.AreEqual(1876.96875f, first.Health, 0.05f);
        }

        [Test]
        public void ReserveThree_EnablesProtectedSeries_AndOnlyFirstInitialHit()
        {
            var first = Enemy(350f); var second = Enemy(600f);
            Assert.AreEqual(7, Loadouts.Slots(Loadouts.Zenitsu)[5]);
            sim.Apply(caster, Order.Cast(1, East)); Run(0.4);
            sim.Apply(caster, Order.Cast(7, East));
            Assert.AreEqual(3.0f - ZenitsuD.BasePassiveChargePerSecond * 0.4f, caster.CastRemaining, 0.01f);
            Assert.AreEqual(0f, ZenitsuD.Of(caster).StoredCharge);
            sim.Apply(caster, Order.Cast(7, -East));
            Assert.AreEqual(3600f, caster.Dash.Speed, 50f);
            Assert.AreEqual(1, caster.Dash.Params.Level);
            Assert.IsFalse(caster.IsDirectOnly, "AoE immunity now requires Yellow 2 LightningForm");
            Until(ThunderLaunchStage.Pause);
            Assert.AreEqual(new Vector2(850f, 0f), caster.Position);
            Assert.AreEqual(1924.05f, first.Health, 0.15f);
            Assert.AreEqual(2000f, second.Health);
            Assert.IsFalse(ZenitsuD.Of(caster).HasMark(first.Id));
            Assert.IsFalse(sim.Apply(caster, Order.Move(East)));
            Assert.IsFalse(sim.Apply(caster, Order.Cast(0, East)));
        }

        [TestCase(3.0d, 75.5625f)]
        [TestCase(6.0d, 139.5f)]
        public void ChargedR_CircleIsHarmless_FinalHitsAllAndBurstsD(double charge, float damage)
        {
            if (charge >= 6.0d)
            {
                sim.AddTalentCurrency(caster, TalentTier.Yellow, 1);
                Assert.IsTrue(sim.UnlockTalent(caster, ZenitsuTalents.LightningForm));
            }
            var first = Enemy(350f); var second = Enemy(600f);
            Start(charge);
            Until(ThunderLaunchStage.Circle);
            Assert.AreEqual(2f * R.CircleRadius * MathF.Sin(MathF.PI / ZenitsuR.CirclePoints) / ZenitsuR.CircleStep, caster.Dash.Speed, 0.01f);
            Assert.IsFalse(caster.IsDirectOnly);
            Assert.IsTrue(caster.Dash.Params.NoUnitHits);
            Until(ThunderLaunchStage.Windup);
            Assert.AreEqual(2000f - damage, first.Health, 0.02f);
            Assert.AreEqual(2000f, second.Health);
            Assert.AreEqual(850f, caster.Position.X, 0.02f);
            Assert.Less(caster.Facing.X, -0.99f);
            Run(0.35);
            Assert.AreEqual(ThunderLaunchStage.Windup, R.Stage);
            Until(ThunderLaunchStage.Final);
            Assert.AreEqual(charge == 6.0d ? 3800f : 3600f, caster.Dash.Speed, 0.05f);
            Assert.AreEqual(charge == 6.0d ? 2 : 1, caster.Dash.Params.Level);
            Until(ThunderLaunchStage.None);
            Assert.AreEqual(2000f - damage * 2f, first.Health, 0.02f);
            Assert.AreEqual(2000f - damage, second.Health, 0.02f);
            Assert.AreEqual(-150f, caster.Position.X, 0.02f);
            Assert.IsTrue(ZenitsuD.Of(caster).HasMark(first.Id));
            Assert.IsTrue(ZenitsuD.Of(caster).HasMark(second.Id));
            Run(0.6);
            Assert.AreEqual(2000f - damage * 2f - 61.03125f, first.Health, 0.02f);
            Assert.AreEqual(0f, caster.LockRemaining);
            Assert.IsFalse(R.OwnTarget || ZenitsuD.Of(caster).Finishing);
            Assert.AreEqual(3, R.HitTargets.Count);
        }

        [Test]
        public void LaunchArc_ReachesAuthoredApex_LandsAtTwoSeconds_AndBlocksKnockback()
        {
            var target = Enemy(350f);
            Start(3);
            while (R.LastAirTick < 0) sim.Step();
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, target), 0.01f);
            Run(ZenitsuR.RiseDuration);
            Assert.AreEqual(R.AirHeight, ZenitsuE.HeightOf(sim, target), 1f);
            Assert.IsTrue(target.IsStunned);
            sim.ApplyKnockback(target, caster, Vector2.UnitY, 500f, 0.1f);
            Assert.IsNull(target.Knockback);
            Run(1.2);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, target), 0.01f);
            Assert.IsFalse(target.IsStunned);
        }

        [Test]
        public void LateHit_ExtendsInitialDashPastItsOriginalRange()
        {
            Enemy(1150f);
            Start(3);
            Until(ThunderLaunchStage.Pause);
            Assert.AreEqual(1650f, caster.Position.X, 0.02f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChargedMissOrLethalLaunch_HasNoCircleOrLeakedLock(bool lethal)
        {
            var victim = Enemy(lethal ? 350f : 5000f);
            var next = Enemy(lethal ? 750f : 5500f);
            if (lethal) sim.ApplyDamage(caster, victim, 1930f);
            Start(3);
            Until(ThunderLaunchStage.None);
            Assert.AreEqual(lethal ? 850f : 1200f, caster.Position.X, 0.02f);
            Assert.AreEqual(2000f, next.Health);
            Assert.IsFalse(R.OwnTarget || ZenitsuD.Of(caster).Finishing);
            Assert.AreEqual(0f, caster.LockRemaining);
        }

        [Test]
        public void KillingPrimaryDuringFinalDash_DoesNotSkipLaterCollateral()
        {
            var primary = Enemy(350f);
            var collateral = Enemy(-50f);
            Start(3.0); Until(ThunderLaunchStage.Windup);
            sim.ApplyDamage(caster, primary, 1850f);
            Until(ThunderLaunchStage.None);
            Assert.IsFalse(primary.IsAlive);
            Assert.AreEqual(1924.4375f, collateral.Health, 0.02f);
            Assert.AreEqual(-150f, caster.Position.X, 0.02f);
        }

        [TestCase(ThunderLaunchStage.Pause)]
        [TestCase(ThunderLaunchStage.Circle)]
        [TestCase(ThunderLaunchStage.Windup)]
        public void SubTickStun_CancelsEveryPreparationPhaseWithoutLeakingControl(ThunderLaunchStage stage)
        {
            var target = Enemy(350f);
            Start(3.0); Until(stage);
            sim.ApplyModifier<StunModifier>(caster, target, Simulation.TickDt / 3f);
            Assert.IsFalse(R.Sequencing);
            Assert.IsNull(caster.Dash);
            Assert.AreEqual(0f, caster.LockRemaining);
            Run(3);
            Assert.AreEqual(1924.4375f, target.Health, 0.02f);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, target));
            Assert.IsTrue(sim.Apply(caster, Order.Move(East)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Death_StopsSequence_AndAnAlreadyLaunchedVictimStillLands(bool casterDies)
        {
            var target = Enemy(350f);
            Start(3); Until(ThunderLaunchStage.Pause);
            sim.ApplyDamage(casterDies ? target : caster, casterDies ? caster : target, 10000f);
            Run(3);
            Assert.IsFalse(R.Sequencing || R.OwnTarget);
            Assert.IsNull(caster.Dash);
            Assert.AreEqual(0f, caster.LockRemaining);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, target));
        }

        [Test]
        public void InterruptedCharge_ReturnsHeldAndStoredCharge()
        {
            var target = Enemy(5000f);
            sim.Apply(caster, Order.Cast(1, East)); Run(0.4);
            sim.Apply(caster, Order.Cast(7, East)); Run(1);
            sim.ApplyModifier<StunModifier>(caster, target, 0.1f); Run(0.2);
            Assert.AreEqual(4f + ZenitsuD.BasePassiveChargePerSecond * 1.6f, ZenitsuD.Of(caster).StoredCharge, 0.02f);
            Assert.IsFalse(R.Sequencing);
            Assert.AreEqual(0f, R.CooldownRemaining, "Zenitsu hero trait: interrupted R must not go on cooldown.");
        }

        [Test]
        public void EveryStage_RoundTripsAndRejectsAnInvalidStage()
        {
            Enemy(350f); Start(3);
            for (int i = Ticks(4); i > 0; i--)
            {
                byte[] snapshot = Snapshot(sim);
                var mirror = new Simulation(false);
                using (var reader = new BinaryReader(new MemoryStream(snapshot))) mirror.ReadState(reader);
                // Snapshot directions are normalized at the trust boundary; R's own bytes must stay exact.
                using (var a = new MemoryStream())
                using (var b = new MemoryStream())
                {
                    var write = typeof(ZenitsuR).GetMethod("Write", BindingFlags.Instance | BindingFlags.NonPublic);
                    write.Invoke(R, new object[] { new BinaryWriter(a) });
                    write.Invoke(ZenitsuR.Of(mirror.GetUnit(caster.Id)), new object[] { new BinaryWriter(b) });
                    CollectionAssert.AreEqual(a.ToArray(), b.ToArray());
                }
                Assert.AreEqual(caster.Position, mirror.GetUnit(caster.Id).Position);
                Assert.AreEqual(ZenitsuE.HeightOf(sim, sim.GetUnit(1)), ZenitsuE.HeightOf(mirror, mirror.GetUnit(1)), 0.01f);
                sim.Step();
            }
            using (var stream = new MemoryStream())
            {
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(ZenitsuR).GetMethod("Write", flags).Invoke(R, new object[] { new BinaryWriter(stream) });
                byte[] bytes = stream.ToArray(); bytes[0] = 255;
                var error = Assert.Throws<TargetInvocationException>(() => typeof(ZenitsuR).GetMethod("Read", flags)
                    .Invoke(R, new object[] { new BinaryReader(new MemoryStream(bytes)), sim, caster }));
                Assert.IsInstanceOf<InvalidDataException>(error.InnerException);
            }
        }

        static byte[] Snapshot(Simulation world)
        {
            using (var stream = new MemoryStream())
            { world.WriteState(new BinaryWriter(stream)); return stream.ToArray(); }
        }

        [Test]
        public void Series_ReplaysThroughDelayedSnapshots()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu, remoteAt: new Vector2(350f, 0f));
            link.Tick(Order.Cast(7, East));
            for (int i = Ticks(3.0) - 1; i > 0; i--) link.Tick(Order.None);
            link.Tick(Order.Cast(7, East));
            for (int i = Ticks(3.5); i > 0; i--) link.Tick(Order.None);
            Assert.AreEqual(787.84375f, link.ServerRemote.Health, 3f);
            Assert.AreEqual(link.ServerRemote.Health, link.ClientRemote.Health);
            Assert.AreEqual(link.ServerUnit.Position, link.Client.OwnUnit.Position);
            Assert.AreEqual(0f, link.MaxCorrection, 0.02f);
        }

        [TestCase(ThunderLaunchStage.Pause)]
        [TestCase(ThunderLaunchStage.Circle)]
        [TestCase(ThunderLaunchStage.Windup)]
        public void ChargedR_DoesNotFollowEnemyWhoTeleportsAwayDuringSequence(ThunderLaunchStage stage)
        {
            var target = Enemy(350f);
            Start(3);
            Until(stage);
            float hpAfterLaunch = target.Health;

            // Simulate W-seal / blink displacement away from the knockup spot (with optional temporary untargetability).
            sim.DisplaceUnit(target);
            target.Position = new Vector2(2500f, 1200f);

            Until(ThunderLaunchStage.None);
            Assert.AreEqual(-150f, caster.Position.X, 0.5f, "Zenitsu R must finish through the original knockup spot, not chase the enemy.");
            Assert.AreEqual(0f, caster.Position.Y, 0.5f, "Zenitsu R must not turn toward the teleported enemy.");
            Assert.AreEqual(hpAfterLaunch, target.Health, 0.02f, "Teleported enemy must not be hit by Final dash.");
            Assert.IsFalse(ZenitsuD.Of(caster).HasMark(target.Id));
        }
    }
}
