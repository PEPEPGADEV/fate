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
            float expectedSpeed = R.MinSpeed + (R.MaxSpeed - R.MinSpeed) * (1.6f / R.CastTime);
            Assert.AreEqual(expectedSpeed, caster.Dash.Speed, 5f);
            Assert.AreEqual(1, caster.Dash.Params.Level);
            Assert.IsFalse(caster.IsDirectOnly);
            Until(ThunderLaunchStage.None);
            Assert.Less(first.Health, 2000f);
            Assert.AreEqual(first.Health, second.Health);
            Assert.AreEqual(new Vector2(1200f, 0f), caster.Position);
            Assert.IsFalse(first.IsStunned || second.IsStunned);
            Assert.IsTrue(ZenitsuD.Of(caster).Finishing);
            Assert.AreEqual(0f, R.AirRemaining);
            float hpBeforeBurst = first.Health;
            Run(0.6);
            Assert.AreEqual(hpBeforeBurst - caster.Agility * ZenitsuD.Of(caster).DamageMultiplier * (1f - first.MagicResistance), first.Health, 0.05f);
        }

        [TestCase(3.0d)]
        [TestCase(6.0d)]
        public void ChargedR_LiftsWithoutAirStun_Circles_AndSecondDashStunsBriefly(double charge)
        {
            if (charge >= 6.0d)
            {
                sim.AddTalentCurrency(caster, TalentTier.Yellow, 1);
                Assert.IsTrue(sim.UnlockTalent(caster, ZenitsuTalents.LightningForm));
            }
            var first = Enemy(350f); var second = Enemy(600f);
            Start(charge);
            Assert.AreEqual(charge == 6.0d ? 3000f : 2000f, caster.Dash.Speed, 5f);
            Assert.AreEqual(charge == 6.0d ? 2 : 1, caster.Dash.Params.Level);
            Until(ThunderLaunchStage.Pause);
            Assert.IsTrue(R.OwnTarget, "Charged R lifts first target into air");
            Assert.IsFalse(first.IsStunned, "Charged R must NOT stun while airborne");
            Assert.AreEqual(2000f, second.Health);
            Until(ThunderLaunchStage.Circle);
            Assert.IsFalse(first.IsStunned, "Target remains unstunned during circle");
            Until(ThunderLaunchStage.Final);
            Assert.AreEqual(charge == 6.0d ? 3000f : 2000f, caster.Dash.Speed, 5f);
            bool sawSecondHitStun = false;
            float maxSecondHitStun = 0f;
            for (int i = Ticks(3); i > 0 && R.Stage != ThunderLaunchStage.None; i--)
            {
                sim.Step();
                if (first.IsStunned)
                {
                    sawSecondHitStun = true;
                    if (first.MaxStunRemaining > maxSecondHitStun) maxSecondHitStun = first.MaxStunRemaining;
                }
            }
            Assert.AreEqual(ThunderLaunchStage.None, R.Stage);
            float progress = (float)(charge / R.CastTime);
            float mult = R.MinDamageMultiplier + (R.MaxDamageMultiplier - R.MinDamageMultiplier) * progress;
            float dmg = caster.Agility * mult * (charge >= 6.0d ? 1f : 1f - first.MagicResistance);
            Assert.AreEqual(2000f - dmg * 2f, first.Health, 0.15f);
            Assert.AreEqual(2000f - dmg, second.Health, 0.15f);
            Assert.IsTrue(sawSecondHitStun, "Second R dash must apply short 0.35s stun");
            Assert.LessOrEqual(maxSecondHitStun, R.FinalStun + 0.02f);
            Assert.IsTrue(ZenitsuD.Of(caster).HasMark(first.Id));
            Assert.IsTrue(ZenitsuD.Of(caster).HasMark(second.Id));
            Run(0.6);
            float burst = caster.Agility * ZenitsuD.Of(caster).DamageMultiplier * (1f - first.MagicResistance);
            Assert.AreEqual(2000f - dmg * 2f - burst, first.Health, 0.15f);
            Assert.IsFalse(first.IsStunned, "Short 0.35s second-hit stun expires cleanly");
            Assert.AreEqual(50f, ZenitsuMarkSlowModifier.Of(first).SlowPercent, 0.01f);
            Assert.AreEqual(0f, caster.LockRemaining);
            Assert.IsFalse(R.OwnTarget || ZenitsuD.Of(caster).Finishing);
            Assert.AreEqual(3, R.HitTargets.Count);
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
            for (int i = Ticks(1.5); i > 0; i--)
            {
                byte[] snapshot = Snapshot(sim);
                var mirror = new Simulation(false);
                using (var reader = new BinaryReader(new MemoryStream(snapshot))) mirror.ReadState(reader);
                using (var a = new MemoryStream())
                using (var b = new MemoryStream())
                {
                    var write = typeof(ZenitsuR).GetMethod("Write", BindingFlags.Instance | BindingFlags.NonPublic);
                    write.Invoke(R, new object[] { new BinaryWriter(a) });
                    write.Invoke(ZenitsuR.Of(mirror.GetUnit(caster.Id)), new object[] { new BinaryWriter(b) });
                    CollectionAssert.AreEqual(a.ToArray(), b.ToArray());
                }
                Assert.AreEqual(caster.Position, mirror.GetUnit(caster.Id).Position);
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
            for (int i = Ticks(4.0); i > 0; i--) link.Tick(Order.None);
            Assert.Less(link.ServerRemote.Health, link.ServerRemote.MaxHealth);
            Assert.AreEqual(link.ServerRemote.Health, link.ClientRemote.Health);
            Assert.AreEqual(link.ServerUnit.Position, link.Client.OwnUnit.Position);
            Assert.AreEqual(0f, link.MaxCorrection, 0.02f);
        }
    }
}
