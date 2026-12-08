using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuFTests
    {
        Simulation sim;
        Unit caster;
        ZenitsuF F => ZenitsuF.Of(caster);
        static readonly Vector2 East = new Vector2(1000f, 0f);

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            caster = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            sim.AddTalentCurrency(caster, TalentTier.Yellow, 2);
            Assert.IsTrue(sim.UnlockTalent(caster, ZenitsuTalents.RicochetFlash));
            Assert.IsTrue(sim.UnlockTalent(caster, ZenitsuTalents.LightningForm));
        }

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void Start(double charge) { Assert.IsTrue(sim.Apply(caster, Order.Cast(4, Vector2.Zero))); Run(charge); }
        void Point(Vector2 point) => Assert.IsTrue(sim.Apply(caster, Order.Cast(0, point)));
        void Release() => Assert.IsTrue(sim.Apply(caster, Order.Cast(2, Vector2.Zero)));

        [Test]
        public void Planning_UsesStoredChargeAndSwapsOnlyQW_ClampsEachLeg()
        {
            sim.Apply(caster, Order.Cast(1, Vector2.Zero)); Run(caster.Abilities[1].CastTime);
            Start(0);
            Assert.AreEqual(3f, F.GatheredCharge(caster), 0.001f);
            Assert.AreEqual(12f, caster.CastRemaining, 0.001f);
            Assert.AreEqual(0f, ZenitsuD.Of(caster).StoredCharge);
            Assert.AreSame(F.RouteQ, sim.ActiveForm(caster, 0));
            Assert.AreSame(F.RouteW, sim.ActiveForm(caster, 2));
            Assert.AreSame(caster.Abilities[3], sim.ActiveForm(caster, 3));
            Assert.IsFalse(sim.Apply(caster, Order.Cast(0, new Vector2(15f, 0f))));
            Point(new Vector2(float.MaxValue, 0f));
            Point(East * 2f); Point(Vector2.Zero);
            Assert.AreEqual(East, F.Points[0]);
            Assert.AreEqual(East, F.Points[2]);
            Assert.IsFalse(sim.Apply(caster, Order.Cast(0, East * 3f)));
            Assert.AreSame(F, caster.Casting);
        }

        [Test]
        public void EmptyRelease_HasNoBlastOrDashAndPaysCooldown()
        {
            Start(0.5);
            Assert.IsFalse(sim.Apply(caster, Order.Cast(0, East)));
            Release(); Run(2);
            Assert.IsNull(caster.Casting); Assert.IsNull(caster.Dash);
            Assert.IsFalse(F.Releasing); Assert.AreEqual(-1, F.LastReleaseTick);
            Assert.Greater(F.CooldownRemaining, 72f);
        }

        [Test]
        public void PartialRelease_BlastOnlyPushes_ThenHitsEveryTargetOnceAndFinishesMarks()
        {
            var nearby = sim.Spawn(1, new Vector2(0f, 300f), 2000f, 0f);
            var victim = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 0f, Loadouts.Zenitsu);
            Start(5); Point(East); Point(Vector2.Zero); Release();
            Assert.IsNotNull(nearby.Knockback); Assert.IsFalse(nearby.IsStunned);
            Assert.AreEqual(2000f, nearby.Health);
            Assert.IsTrue(F.Releasing); Assert.IsFalse(sim.Apply(caster, Order.Move(East)));
            Run(1.25); Assert.IsNull(caster.Dash);
            Assert.AreEqual(650f, nearby.Position.Y, 0.01f);
            Run(0.25);
            Assert.AreEqual(5500f, caster.Dash.Speed, 0.1f);
            Assert.AreEqual(3, caster.Dash.Params.Level); Assert.IsFalse(caster.IsDirectOnly);
            Run(0.4);
            Assert.AreEqual(Vector2.Zero, caster.Position);
            Assert.AreEqual(1839.6875f, victim.Health, 0.1f);
            Assert.IsTrue(ZenitsuD.Of(caster).Finishing);
            CollectionAssert.AreEqual(new[] { victim.Id }, F.HitTargets);
            Run(ZenitsuD.FinisherDelay);
            Assert.Less(victim.Health, 1839.6875f); Assert.IsFalse(victim.IsStunned);
        }

        [Test]
        public void AutomaticRelease_WaitsFifteenSeconds_ButChargeCapsAtTenAndDealsPureDamage()
        {
            var victim = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 0f, Loadouts.Zenitsu);
            Start(10);
            for (int i = 0; i < 10; i++) Point(East * ((i & 1) == 0 ? 1f : 0f));
            Assert.IsFalse(sim.Apply(caster, Order.Cast(0, East * 2f)));
            Run(4.9); Assert.AreSame(F, caster.Casting);
            Assert.AreEqual(10f, F.GatheredCharge(caster));
            Run(0.1); Assert.IsTrue(F.Releasing);
            Run(1.5); Assert.AreEqual(10000f, caster.Dash.Speed, 0.1f);
            Run(0.1); Assert.AreEqual(1572.5f, victim.Health, 0.1f);
            Assert.IsFalse(caster.IsDirectOnly);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Cancellation_RefundsChargeAndRestoresQW(bool stun)
        {
            Start(2.5); Point(East);
            if (stun) sim.ApplyModifier<StunModifier>(caster, caster, Simulation.TickDt * 0.1f);
            else Assert.IsTrue(sim.Apply(caster, Order.Move(East)));
            Assert.IsNull(caster.Casting); Assert.AreEqual(2.5f, ZenitsuD.Of(caster).StoredCharge, 0.001f);
            Assert.AreEqual(0f, F.CooldownRemaining, "Zenitsu hero trait: interrupted F must not go on cooldown."); Assert.IsEmpty(F.Points);
            Assert.AreSame(caster.Abilities[0], sim.ActiveForm(caster, 0));
        }

        [Test]
        public void ReleasePreparation_SurvivesBriefStun_AndKeepsWorldWaypointsAfterDisplacement()
        {
            Start(3); Point(East); Release();
            sim.ApplyModifier<StunModifier>(caster, caster, 0.25f);
            sim.ApplyKnockback(caster, caster, Vector2.UnitY, 350f, 0.25f);
            Run(1.5); Assert.IsNotNull(caster.Dash);
            Run(0.5); Assert.AreEqual(East, caster.Position);
        }

        [Test]
        public void Death_DiscardsPendingRelease()
        {
            Start(1); Point(East); Release();
            sim.ApplyDamage(null, caster, 3000f); Run(2);
            Assert.IsFalse(F.Releasing); Assert.IsEmpty(F.Points); Assert.IsNull(caster.Dash);
        }

        static byte[] Bytes(Simulation world)
        {
            using (var stream = new MemoryStream())
            { using (var writer = new BinaryWriter(stream)) world.WriteState(writer); return stream.ToArray(); }
        }

        void RoundTrip()
        {
            var data = Bytes(sim); var mirror = new Simulation(false);
            using (var reader = new BinaryReader(new MemoryStream(data))) mirror.ReadState(reader);
            CollectionAssert.AreEqual(data, Bytes(mirror));
        }

        [Test]
        public void Snapshots_PreservePlanningReleaseAndMovingRoute()
        {
            Start(3); Point(East); Point(Vector2.Zero); RoundTrip();
            Release(); Run(0.3); RoundTrip();
            Run(1.2); RoundTrip(); Run(0.2); RoundTrip();
        }

        [Test]
        public void RouteOrders_ResimulateThroughDelayedSnapshots()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu);
            link.Server.AddTalentCurrency(link.ServerUnit, TalentTier.Yellow, 1);
            Assert.IsTrue(link.Server.UnlockTalent(link.ServerUnit, ZenitsuTalents.RicochetFlash));
            link.Idle(Ticks(0.25));
            link.Tick(Order.Cast(4, Vector2.Zero));
            link.Idle(Ticks(2));
            link.Tick(Order.Cast(0, East)); link.Tick(Order.Cast(0, Vector2.Zero));
            link.Tick(Order.Cast(2, Vector2.Zero));
            link.Idle(Ticks(3));
            Assert.AreEqual(Vector2.Zero, link.ServerUnit.Position);
            Assert.Less(Vector2.Distance(link.ServerUnit.Position, link.Client.OwnUnit.Position), 0.01f);
            Assert.IsNull(link.Client.OwnUnit.Dash);
        }
    }
}
