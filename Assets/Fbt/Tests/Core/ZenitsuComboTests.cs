// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Reflection;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuComboTests
    {
        Simulation sim;
        Unit caster;
        ZenitsuCombo G => ZenitsuCombo.Of(caster);
        static readonly Vector2 East = new Vector2(1000f, 0f);

        [OneTimeSetUp]
        public void LoadData()
        {
            foreach (var name in new[] { "zenitsu", "zenitsu_abilities" })
                HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/heroes/zenitsu/" + name + ".kv.txt"));
        }

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            caster = sim.Spawn(0, new Vector2(500f, 500f), 100000f, 350f, Loadouts.Zenitsu);
        }
        Unit Enemy(Vector2 at) => sim.Spawn(1, at, 100000f, 350f, Loadouts.Zenitsu);
        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void Start() => Assert.IsTrue(sim.Apply(caster, Order.Cast(9, East)));
        void Until(ThunderComboStage stage)
        {
            for (int i = Ticks(12); i > 0 && G.Stage != stage; i--) sim.Step();
            Assert.AreEqual(stage, G.Stage);
        }
        void Fly() { Start(); Until(ThunderComboStage.Flight); }
        static byte[] Snapshot(Simulation world)
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) world.WriteState(w);
            return stream.ToArray();
        }
        static Simulation Restore(byte[] bytes, bool authority = true)
        {
            var world = new Simulation(authority);
            using var r = new BinaryReader(new MemoryStream(bytes)); world.ReadState(r);
            return world;
        }

        [Test]
        public void Charge_UsesOwnThreeSeconds_StartsCooldown_AndKeepsDReserve()
        {
            sim.Apply(caster, Order.Cast(1, East));
            Run(ZenitsuD.Of(caster).CastTime);
            Assert.AreEqual(3f, ZenitsuD.Of(caster).StoredCharge);
            Start();
            Assert.AreEqual(400f, G.CooldownRemaining);
            Assert.AreEqual(3f, caster.CastRemaining);
            Assert.IsFalse(sim.Apply(caster, Order.Cast(9, East)));
            Assert.IsFalse(sim.Apply(caster, Order.Move(East)));
            Run(2.9);
            Assert.AreEqual(ThunderComboStage.Charging, G.Stage);
            Until(ThunderComboStage.Overcharge);
            Assert.AreEqual(397f, G.CooldownRemaining, 0.01f);
            Assert.AreEqual(3f, ZenitsuD.Of(caster).StoredCharge);
        }

        [Test]
        public void ChargeWindow_TakesDamage_BlocksStunKnockbackAndForeignDashes()
        {
            var enemy = Enemy(East); Start(); var at = caster.Position;
            Assert.AreEqual(100f, sim.ApplyDamage(enemy, caster, 100f));
            Assert.IsNull(sim.ApplyModifier<StunModifier>(caster, enemy, 3f));
            sim.ApplyKnockback(caster, enemy, Vector2.UnitX, 500f, 1f);
            sim.StartDash(caster, null, East, 1000f, DashParams.Default(120f));
            Run(0.5);
            Assert.AreEqual(at, caster.Position);
            Assert.IsNull(caster.Knockback); Assert.IsNull(caster.Dash);
            Assert.AreEqual(ThunderComboStage.Charging, G.Stage);
        }

        [Test]
        public void ChargePulses_UseAreaContextAndAgility_OnCasterClock()
        {
            var target = Enemy(caster.Position + new Vector2(200f, 0f));
            var protectedTarget = Enemy(caster.Position + new Vector2(-200f, 0f));
            Start();
            sim.Apply(protectedTarget, Order.Cast(9, East));
            sim.CompleteCast(protectedTarget);
            float before = target.Health, protectedBefore = protectedTarget.Health;
            caster.TimeScale = 0.5f;
            Run(0.6);
            Assert.AreEqual(before - 2f * caster.Agility * G.PulseDamage * 0.75f, target.Health, 0.02f);
            Assert.IsTrue(target.IsStunned);
            Assert.AreEqual(protectedBefore, protectedTarget.Health);
            Assert.AreEqual(ThunderComboStage.Charging, G.Stage);
        }

        [Test]
        public void Overcharge_DealsBlast_ThenProtectsThroughLaunchAndFlight()
        {
            var target = Enemy(caster.Position + new Vector2(350f, 0f));
            Start(); Run(2.9); float before = target.Health;
            Until(ThunderComboStage.Overcharge);
            Assert.AreEqual(before - caster.Agility * G.BlastDamage * 0.75f, target.Health, 0.02f);
            Assert.IsTrue(target.IsStunned); Assert.IsNotNull(target.Knockback);
            Assert.IsTrue(caster.IsComboProtected);
            Assert.AreEqual(0f, sim.ApplyDamage(target, caster, 1000000f));
            Assert.IsNull(sim.ApplyModifier<StunModifier>(caster, target, 1f));
            Run(1.4); Assert.AreEqual(ThunderComboStage.Overcharge, G.Stage);
            Until(ThunderComboStage.Teleport); Assert.AreEqual(Vector2.Zero, caster.Position);
            Until(ThunderComboStage.Cinematic); Run(2.9); Assert.IsFalse(G.InFlight);
            Until(ThunderComboStage.Flight);
            Assert.AreEqual(30f, G.FlightRemaining, 0.001f);
            Assert.AreEqual(ZenitsuCombo.FlightHeight, ZenitsuE.HeightOf(sim, caster));
            Assert.IsTrue(G.Hidden);
            Assert.AreSame(G.DashAbility, sim.ActiveForm(caster, 0));
        }

        [TestCase(0f, 0f, 0f, -1500f, 0f, 1500f, 0f)]
        [TestCase(300f, 200f, 0f, -1500f, 200f, 1500f, 200f)]
        [TestCase(0f, 0f, 90f, 0f, -1500f, 0f, 1500f)]
        [TestCase(0f, 0f, 45f, -1500f, -1500f, 1500f, 1500f)]
        [TestCase(0f, 0f, 180f, 1500f, 0f, -1500f, 0f)]
        public void Line_IsClippedToArenaAtCursorAndWheelAngle(float x, float y, float degrees, float ax, float ay, float bx, float by)
        {
            Assert.IsTrue(ZenitsuCombo.CalculateRoute(new Vector2(x, y), degrees * MathF.PI / 180f, out var a, out var b));
            Assert.Less(Vector2.Distance(new Vector2(ax, ay), a), 0.01f);
            Assert.Less(Vector2.Distance(new Vector2(bx, by), b), 0.01f);
        }

        // Created by ChatGPT/Codex: a nearly vertical line can reach a side edge before the top edge.
        [Test]
        public void LineNearSide_DoesNotBendWhenClippedAlmostParallelToTheEdge()
        {
            float angle = MathF.PI / 2f - 0.0005f;
            var cursor = new Vector2(1499.9f, 0f);
            Assert.IsTrue(ZenitsuCombo.CalculateRoute(cursor, angle, out var from, out var to));
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            Assert.Less(MathF.Abs((to.X - from.X) * direction.Y - (to.Y - from.Y) * direction.X), 0.001f);
            Assert.AreEqual(1500f, to.X); Assert.Less(to.Y, 250f);
            Assert.AreEqual(-1500f, from.Y);
        }

        [TestCase(float.NaN, 0f)]
        [TestCase(0f, float.PositiveInfinity)]
        [TestCase(1600f, 0f)]
        public void InvalidLine_SpendsNoCharge(float x, float angle)
        {
            Fly(); float before = G.FlightRemaining;
            Assert.IsFalse(sim.Apply(caster, Order.CastLine(0, new Vector2(x, 0f), angle)));
            Assert.AreEqual(before, G.FlightRemaining); Assert.IsTrue(G.Ready);
        }

        [Test]
        public void Dash_SpendsThreeOnce_HoldsBlink_HitsAlongLine_AndReturnsToTop()
        {
            Fly();
            var target = Enemy(Vector2.Zero); var offLine = Enemy(new Vector2(0f, 400f));
            Assert.IsTrue(sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0f)));
            Assert.AreEqual(27f, G.FlightRemaining, 0.001f);
            Assert.IsFalse(sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 1f)));
            Assert.IsFalse(sim.Apply(caster, Order.Cast(4, East)));
            Run(0.2); Assert.AreEqual(ThunderComboStage.DashPrecast, G.Stage);
            Until(ThunderComboStage.Blink); Run(0.25); Assert.IsNull(caster.Dash);
            Until(ThunderComboStage.Dash);
            Assert.AreEqual(4000f, caster.Dash.Speed, 0.01f);
            Assert.AreEqual(3, caster.Dash.Params.Level);
            Assert.AreEqual(0f, G.Height);
            // Keep ambient strikes away from both victims while isolating dash/finisher damage.
            var noAmbient = typeof(ZenitsuCombo).GetField("nextLightning", BindingFlags.Instance | BindingFlags.NonPublic);
            noAmbient.SetValue(G, 10f);
            float before = target.Health, offBefore = offLine.Health;
            Until(ThunderComboStage.Return);
            Assert.AreEqual(before - caster.Agility * G.DashAbility.DamageMultiplier * 0.75f, target.Health, 0.02f);
            Assert.AreEqual(offBefore, offLine.Health);
            Assert.IsTrue(ZenitsuD.Of(caster).Finishing);
            Assert.Greater(caster.Position.X, 1499f);
            Until(ThunderComboStage.Flight);
            Assert.AreEqual(Vector2.Zero, caster.Position);
            Run(0.6);
            Assert.AreEqual(0f, ZenitsuD.Of(caster).StoredCharge);
            Assert.Greater(G.FlightRemaining, 27f - 2f);
            Assert.AreEqual(before - caster.Agility * (G.DashAbility.DamageMultiplier + ZenitsuD.Of(caster).DamageMultiplier) * 0.75f, target.Health, 0.03f);
        }

        [Test]
        public void LowCharge_AllowsOneFinalDash_EndsWhereItStops_AndRestoresSlots()
        {
            Fly(); Run(28.5);
            Assert.IsTrue(sim.Apply(caster, Order.CastLine(0, Vector2.Zero, MathF.PI / 2f)));
            Assert.IsTrue(G.EndAfterDash);
            Assert.IsFalse(sim.Apply(caster, Order.CastLine(0, East, 0f)));
            Until(ThunderComboStage.None);
            Assert.AreEqual(1500f, caster.Position.Y, 0.01f);
            Assert.IsFalse(caster.IsComboProtected || G.Hidden);
            Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, caster));
            Assert.AreSame(caster.Abilities[0], sim.ActiveForm(caster, 0));
            Assert.IsTrue(sim.Apply(caster, Order.Move(East)));
        }

        [Test]
        public void NaturalExpiry_LowersDuringLastSecond_AndDropsAllProtection()
        {
            Fly(); Run(29.5);
            Assert.AreEqual(ZenitsuCombo.FlightHeight * 0.5f, G.Height, 1f);
            Run(0.5);
            Assert.IsFalse(G.Active); Assert.AreEqual(0f, G.Height);
            var enemy = Enemy(East);
            Assert.Greater(sim.ApplyDamage(enemy, caster, 10f), 0f);
        }

        [Test]
        public void ChargeDeath_CancelsEverything_AndStillPaysCooldown()
        {
            var enemy = Enemy(East); Start(); Run(1f);
            sim.ApplyDamage(enemy, caster, 1000000f);
            Assert.IsFalse(G.Active); Assert.IsNull(caster.Casting);
            Assert.AreEqual(399f, G.CooldownRemaining, 0.01f);
        }

        [Test]
        public void SnapshotEveryStage_ResumesIdenticalRandomLightningDamageAndMotion()
        {
            Enemy(Vector2.Zero); Start();
            var stages = new HashSet<ThunderComboStage>();
            for (int i = 0; i < Ticks(10f); i++)
            {
                if (G.Ready && i == Ticks(8f)) sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0.47f));
                stages.Add(G.Stage);
                var bytes = Snapshot(sim); var resumed = Restore(bytes);
                CollectionAssert.AreEqual(bytes, Snapshot(resumed));
                sim.Step(); resumed.Step();
                Assert.AreEqual(G.Stage, ZenitsuCombo.Of(resumed.GetUnit(caster.Id)).Stage);
                Assert.AreEqual(sim.GetUnit(1).Health, resumed.GetUnit(1).Health, 0.01f);
                Assert.Less(Vector2.Distance(caster.Position, resumed.GetUnit(caster.Id).Position), 0.002f);
                CollectionAssert.AreEqual(G.LightningPositions, ZenitsuCombo.Of(resumed.GetUnit(caster.Id)).LightningPositions);
            }
            foreach (ThunderComboStage stage in Enum.GetValues(typeof(ThunderComboStage)))
                if (stage != ThunderComboStage.None) CollectionAssert.Contains(stages, stage);
        }

        [Test]
        public void Mirror_AnimatesLightningWithoutAuthorityDamageOrModifiers()
        {
            var target = Enemy(Vector2.Zero); Fly();
            var mirror = Restore(Snapshot(sim), false); var own = mirror.GetUnit(caster.Id);
            float before = mirror.GetUnit(target.Id).Health;
            mirror.Apply(own, Order.CastLine(0, Vector2.Zero, 0f));
            for (int i = Ticks(2f); i > 0; i--) mirror.Step();
            Assert.AreEqual(before, mirror.GetUnit(target.Id).Health);
            Assert.IsFalse(mirror.GetUnit(target.Id).IsStunned);
            Assert.Greater(ZenitsuCombo.Of(own).LastDashTick, 0);
        }

        [Test]
        public void LossyLink_PreservesRotatedLineAndFlightState()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Zenitsu, remoteAt: new Vector2(0f, 1400f));
            link.DropInput = t => t % 11 == 0; link.DropChunk = (t, i) => t % 13 == 0;
            for (int i = 0; i < Ticks(11); i++)
                link.Tick(i == Ticks(0.5) ? Order.Cast(9, East)
                    : i == Ticks(8.5) ? Order.CastLine(0, Vector2.Zero, MathF.PI / 2f) : Order.None);
            var server = ZenitsuCombo.Of(link.ServerUnit); var client = ZenitsuCombo.Of(link.Client.OwnUnit);
            Assert.Greater(link.SnapshotsApplied, 20);
            Assert.AreEqual(server.Stage, client.Stage);
            Assert.Less(Vector2.Distance(server.RouteEnd, client.RouteEnd), 0.01f);
            Assert.Less(Vector2.Distance(link.ServerUnit.Position, link.Client.OwnUnit.Position), 0.1f);
            Assert.Greater(server.LastDashTick, 0);
        }

        [Test]
        public void InputPacket_RoundTripsAngle_WithOrdinaryAndTargetedOrders()
        {
            var frames = new[] { new InputFrame(1, Order.CastLine(0, East, 1.234f)), new InputFrame(2, Order.CastOn(8, 1, East)) };
            var read = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(InputPacket.Write(frames), read));
            Assert.AreEqual(1.234f, read[0].Order.Angle);
            Assert.AreEqual(1, read[1].Order.TargetUnitId); Assert.AreEqual(0f, read[1].Order.Angle);
        }

        // Created by ChatGPT/Codex: the base KV bonus is zero; upgraded D must refill the right meter.
        [TestCase(false)]
        [TestCase(true)]
        public void MarkChargeBonus_RefillsFlight_ThenReserveAfterLastDash(bool final)
        {
            Fly(); if (final) Run(28.5);
            Enemy(Vector2.Zero);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ZenitsuD).GetField("markChargeGain", flags).SetValue(ZenitsuD.Of(caster), 2f);
            typeof(ZenitsuCombo).GetField("nextLightning", flags).SetValue(G, 10f);
            sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0f)); Until(ThunderComboStage.Return);
            var d = ZenitsuD.Of(caster);
            float before = G.FlightRemaining;
            for (int i = Ticks(1f); i > 0 && d.Finishing; i--) { before = G.FlightRemaining; sim.Step(); }
            Assert.Greater(d.LastBurstTick, 0);
            Assert.AreEqual(final ? 2f : 0f, d.StoredCharge);
            Assert.AreEqual(final ? 0f : Math.Min(G.FlightDuration, before - Simulation.TickDt + 2f), G.FlightRemaining, 0.001f);
        }

        // Created by ChatGPT/Codex: custom lifts and LVL clashes have separate motion paths from ordinary knockback.
        [TestCase(3, 6f)]
        [TestCase(7, 3f)]
        public void ChargeAnchor_RefusesEnemyEAndRLifts(int index, float charge)
        {
            var enemy = Enemy(caster.Position - new Vector2(350f, 0f));
            var at = caster.Position; Start();
            typeof(ZenitsuD).GetMethod("AddCharge", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(ZenitsuD.Of(enemy), new object[] { charge });
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(index, caster.Position + East)));
            if (enemy.Casting != null) Assert.IsTrue(sim.Apply(enemy, Order.Cast(index, East)));
            Run(0.4);
            Assert.Less(caster.Health, caster.MaxHealth);
            Assert.AreEqual(at, caster.Position); Assert.AreEqual(0f, ZenitsuE.HeightOf(sim, caster));
            Assert.AreEqual(ThunderComboStage.Charging, G.Stage);
            Assert.IsFalse(ZenitsuE.Of(enemy).OwnTarget || ZenitsuR.Of(enemy).OwnTarget);
        }

        [TestCase(2, DashEnd.Completed)]
        [TestCase(3, DashEnd.Collide)]
        [TestCase(4, DashEnd.Collide)]
        public void ComboDash_OnlyClashesWithEqualOrHigherLevel(int level, DashEnd expected)
        {
            Fly();
            typeof(ZenitsuCombo).GetField("nextLightning", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(G, 10f);
            sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0f)); Until(ThunderComboStage.Dash);
            var enemy = Enemy(new Vector2(1000f, 0f));
            var p = DashParams.Default(120f); p.Level = level;
            sim.StartDash(enemy, null, new Vector2(-1500f, 0f), 4000f, p);
            Until(ThunderComboStage.Return);
            Assert.AreEqual(expected, caster.LastDashEnd);
            Assert.IsTrue(G.Protected);
            Until(ThunderComboStage.Flight);
            Assert.AreEqual(Vector2.Zero, caster.Position);
        }

        [TestCase(ThunderComboStage.Overcharge)]
        [TestCase(ThunderComboStage.Teleport)]
        [TestCase(ThunderComboStage.Cinematic)]
        [TestCase(ThunderComboStage.Flight)]
        [TestCase(ThunderComboStage.DashPrecast)]
        [TestCase(ThunderComboStage.Blink)]
        [TestCase(ThunderComboStage.Dash)]
        [TestCase(ThunderComboStage.Return)]
        public void DeathDuringAnyStage_ClearsProtectionMotionAndSpellbook(ThunderComboStage stage)
        {
            Start();
            if (stage >= ThunderComboStage.DashPrecast)
            {
                Until(ThunderComboStage.Flight); sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0f));
            }
            Until(stage);
            sim.ApplyDamage(caster, caster, caster.MaxHealth);
            Assert.IsFalse(G.Active || G.Hidden || caster.IsComboProtected);
            Assert.IsNull(caster.Dash); Assert.IsNull(caster.Casting);
            Assert.AreEqual(0f, G.Height);
            Assert.AreSame(caster.Abilities[0], sim.ActiveForm(caster, 0));
            Assert.DoesNotThrow(() => Restore(Snapshot(sim)));
        }

        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(5, true)]
        [TestCase(9, true)]
        [TestCase(98, false)]
        public void Snapshot_RejectsInvalidStageTimersAndLightningCount(int offset, bool floating)
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var stream = new MemoryStream();
            typeof(ZenitsuCombo).GetMethod("Write", flags).Invoke(G, new object[] { new BinaryWriter(stream) });
            var bytes = stream.ToArray();
            if (floating) Array.Copy(BitConverter.GetBytes(float.NaN), 0, bytes, offset, 4);
            else bytes[offset] = 255;
            var error = Assert.Throws<TargetInvocationException>(() => typeof(ZenitsuCombo).GetMethod("Read", flags)
                .Invoke(G, new object[] { new BinaryReader(new MemoryStream(bytes)), sim }));
            Assert.IsInstanceOf<InvalidDataException>(error.InnerException);
        }
    }
}
