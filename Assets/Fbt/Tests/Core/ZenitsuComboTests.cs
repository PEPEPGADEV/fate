using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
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
        public void LoadData() => MobaFightingSystemsTests.LoadAllData();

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
            float reserveBefore = ZenitsuD.Of(caster).StoredCharge;
            Assert.AreEqual(3f + ZenitsuD.BasePassiveChargePerSecond * ZenitsuD.Of(caster).CastTime, reserveBefore, 0.02f);
            Start();
            Assert.AreEqual(500f, G.CooldownRemaining);
            Assert.AreEqual(3f, caster.CastRemaining);
            Assert.IsFalse(sim.Apply(caster, Order.Cast(9, East)));
            Assert.IsFalse(sim.Apply(caster, Order.Move(East)));
            Run(2.9);
            Assert.AreEqual(ThunderComboStage.Charging, G.Stage);
            Until(ThunderComboStage.Overcharge);
            Assert.AreEqual(497f, G.CooldownRemaining, 0.01f);
            Assert.AreEqual(reserveBefore + ZenitsuD.BasePassiveChargePerSecond * 3f, ZenitsuD.Of(caster).StoredCharge, 0.05f);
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
            Assert.IsFalse(target.IsStunned, "Combo charge pulses must not stun");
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
            Assert.IsFalse(target.IsStunned, "Combo overcharge blast must not stun"); Assert.IsNotNull(target.Knockback);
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

        // A nearly vertical line can reach a side edge before the top edge.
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
            Assert.IsTrue(G.Hidden, "Zenitsu 3D model stays hidden during G-Q dash");
            Assert.IsTrue(caster.RevealsOwnerToEnemies, "Zenitsu must be revealed on map/FoW during G-Q dash");
            Assert.AreEqual(4000f, caster.Dash.Speed, 0.01f);
            Assert.AreEqual(3, caster.Dash.Params.Level);
            Assert.AreEqual(0f, G.Height);
            // Keep ambient strikes away from both victims while isolating dash/finisher damage.
            G.nextLightning = 10f;
            float before = target.Health, offBefore = offLine.Health;
            Until(ThunderComboStage.Return);
            Assert.AreEqual(before - caster.Agility * G.DashAbility.DamageMultiplier * 0.75f, target.Health, 0.02f);
            Assert.AreEqual(offBefore, offLine.Health);
            Assert.IsFalse(target.IsStunned, "Combo dash must not stun");
            Assert.IsTrue(ZenitsuD.Of(caster).Finishing);
            Assert.Greater(caster.Position.X, 1499f);
            Until(ThunderComboStage.Flight);
            Assert.AreEqual(Vector2.Zero, caster.Position);
            float chargeAtFlight = ZenitsuD.Of(caster).StoredCharge;
            Run(0.6);
            Assert.AreEqual(chargeAtFlight + ZenitsuD.BasePassiveChargePerSecond * 0.6f, ZenitsuD.Of(caster).StoredCharge, 0.02f);
            Assert.Greater(G.FlightRemaining, 27f - 2f);
            Assert.AreEqual(before - caster.Agility * (G.DashAbility.DamageMultiplier + ZenitsuD.Of(caster).DamageMultiplier) * 0.75f, target.Health, 0.03f);
            Assert.IsFalse(target.IsStunned, "D mark burst from a Combo dash must not stun");
        }

        [Test]
        public void FinalComboDash_DBurstAfterComboEnds_DoesNotStun_AndSurvivesSnapshot()
        {
            Assert.AreEqual(0f, G.PulseStun);
            Assert.AreEqual(0f, G.BlastStun);
            Assert.AreEqual(0f, G.LightningStun, 1e-4f);
            Assert.AreEqual(0f, G.DashAbility.StunDuration);

            Fly();
            Run(28.5);
            var target = Enemy(Vector2.Zero);
            G.nextLightning = 10f;
            float before = target.Health;

            Assert.IsTrue(sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0f)));
            Assert.IsTrue(G.EndAfterDash);
            Until(ThunderComboStage.None);
            Assert.IsFalse(G.Active);
            var d = ZenitsuD.Of(caster);
            Assert.IsTrue(d.Finishing, "D finisher must still be pending after final combo dash ends");
            Assert.IsFalse(target.IsStunned);

            // Round-trip snapshot while Finishing with suppressed stun; both live & restored must burst with NO stun.
            var restored = Restore(Snapshot(sim), authority: true);
            var restoredTarget = restored.GetUnit(target.Id);
            var restoredD = ZenitsuD.Of(restored.GetUnit(caster.Id));

            for (int i = Ticks(0.7); i > 0; i--)
            {
                sim.Step();
                restored.Step();
                Assert.IsFalse(target.IsStunned, "Live D burst after final combo dash must never stun");
                Assert.IsFalse(restoredTarget.IsStunned, "Restored D burst after final combo dash must never stun");
            }

            Assert.Greater(d.LastBurstTick, 0);
            Assert.AreEqual(d.LastBurstTick, restoredD.LastBurstTick);
            float expected = before - caster.Agility * (G.DashAbility.DamageMultiplier + d.DamageMultiplier) * 0.75f;
            Assert.AreEqual(expected, target.Health, 0.03f);
            Assert.AreEqual(expected, restoredTarget.Health, 0.03f);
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
            Assert.AreEqual(499f, G.CooldownRemaining, 0.01f);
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
                if (!bytes.AsSpan().SequenceEqual(Snapshot(resumed)))
                    Assert.Fail($"Snapshot round-trip mismatch at tick {i}");
                sim.Step(); resumed.Step();
                var resumedCaster = resumed.GetUnit(caster.Id);
                var resumedCombo = ZenitsuCombo.Of(resumedCaster);
                if (G.Stage != resumedCombo.Stage)
                    Assert.Fail($"Stage mismatch at tick {i}: {G.Stage} != {resumedCombo.Stage}");
                if (MathF.Abs(sim.GetUnit(1).Health - resumed.GetUnit(1).Health) > 0.01f)
                    Assert.Fail($"Health mismatch at tick {i}: {sim.GetUnit(1).Health} != {resumed.GetUnit(1).Health}");
                if (Vector2.Distance(caster.Position, resumedCaster.Position) >= 0.002f)
                    Assert.Fail($"Position mismatch at tick {i}: {caster.Position} vs {resumedCaster.Position}");
                var l1 = G.LightningPositions;
                var l2 = resumedCombo.LightningPositions;
                if (l1.Count != l2.Count)
                    Assert.Fail($"LightningPositions count mismatch at tick {i}: {l1.Count} != {l2.Count}");
                for (int k = 0; k < l1.Count; k++)
                    if (l1[k] != l2[k])
                        Assert.Fail($"LightningPositions[{k}] mismatch at tick {i}: {l1[k]} != {l2[k]}");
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

        // Mark charge bonuses from D never extend combo flight; they always refill ZenitsuD's normal reserve.
        [TestCase(false)]
        [TestCase(true)]
        public void MarkChargeBonus_DoesNotExtendFlight_AddsToReserve(bool final)
        {
            Fly(); if (final) Run(28.5);
            Enemy(Vector2.Zero);
            ZenitsuD.Of(caster).markChargeGain = 2f;
            G.nextLightning = 10f;
            sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0f)); Until(ThunderComboStage.Return);
            var d = ZenitsuD.Of(caster);
            float chargeBeforeBurst = d.StoredCharge;
            float before = G.FlightRemaining;
            int burstTicks = 0;
            for (int i = Ticks(1f); i > 0 && d.Finishing; i--) { before = G.FlightRemaining; sim.Step(); burstTicks++; }
            Assert.Greater(d.LastBurstTick, 0);
            float passiveGain = ZenitsuD.BasePassiveChargePerSecond * (burstTicks * Simulation.TickDt);
            Assert.AreEqual(chargeBeforeBurst + passiveGain + 2f, d.StoredCharge, 0.02f);
            Assert.AreEqual(final ? 0f : Math.Max(0f, before - Simulation.TickDt), G.FlightRemaining, 0.001f);
        }

        // Custom lifts and LVL clashes have separate motion paths from ordinary knockback.
        [TestCase(3, 6f)]
        [TestCase(7, 3f)]
        public void ChargeAnchor_RefusesEnemyEAndRLifts(int index, float charge)
        {
            var enemy = Enemy(caster.Position - new Vector2(350f, 0f));
            var at = caster.Position; Start();
            ZenitsuD.Of(enemy).AddCharge(charge);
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
            G.nextLightning = 10f;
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

        [TestCase(255, 0f, 0f, 0f, 0)]
        [TestCase(0, float.NaN, 0f, 0f, 0)]
        [TestCase(0, 0f, float.NaN, 0f, 0)]
        [TestCase(0, 0f, 0f, float.NaN, 0)]
        [TestCase(0, 0f, 0f, 0f, 255)]
        public void Snapshot_RejectsInvalidStageTimersAndLightningCount(
            int stageByte, float stageRem, float flightRem, float chargeRem, int lightningCount)
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                w.Write((byte)stageByte);
                w.Write(stageRem);
                w.Write(flightRem);
                w.Write(chargeRem);
                w.Write(false);
                for (int i = 0; i < 8; i++) w.Write(0f); // LaunchOrigin, RouteStart, RouteEnd, BlinkPosition
                w.Write(0f); // BlinkHeight
                w.Write(0);  // BlinkEvent
                w.Write(-1L); w.Write(-1L); w.Write(-1L); w.Write(-1L); // Last*Tick
                w.Write(0f); w.Write(0f); w.Write(0f); // nextPulse, nextLightning, timeSinceHeroLightningHit
                w.Write(0u); // random
                w.Write(lightningCount);
            }
            stream.Position = 0;
            Assert.Throws<InvalidDataException>(() => G.Read(new BinaryReader(stream), sim));
        }

        [Test]
        public void Combo_GrantsNoEnemyFogVision_AndHidesSkyVisionWhileInFlight_WhileDashIsVisible()
        {
            const int w = 60, h = 10;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            for (int i = 0; i < w * h; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            for (int r = 0; r < h; r++)
            {
                flags[r * w + 45] = MapNavGrid.NavSightBlocked;
                zones[r * w + 45] = MapNavGrid.ZoneOutside;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, heights);
            var navSim = new Simulation(isAuthority: true, nav: nav);

            var zen = navSim.Spawn(0, nav.CellCenter(43, 5), 100000f, 350f, Loadouts.Zenitsu);
            var ally = navSim.Spawn(0, nav.CellCenter(43, 7), 100000f, 350f, Loadouts.Ikki);
            var enemy = navSim.Spawn(1, nav.CellCenter(51, 5), 100000f, 350f, Loadouts.Ikki);

            Assert.IsFalse(navSim.HasTeamEnemyFogVision(0));
            Assert.IsFalse(navSim.IsVisibleToTeam(enemy, 0));

            var combo = ZenitsuCombo.Of(zen);
            Assert.IsTrue(navSim.Apply(zen, Order.Cast(9, zen.Position + East)));
            for (int i = Ticks(3.0); i > 0 && combo.Stage != ThunderComboStage.Overcharge; i--) navSim.Step();
            Assert.AreEqual(ThunderComboStage.Overcharge, combo.Stage);
            combo.nextLightning = 100f;

            Assert.IsFalse(zen.GrantsEnemyFogVision);
            Assert.IsFalse(navSim.HasTeamEnemyFogVision(0));
            Assert.IsFalse(navSim.IsVisibleToTeam(enemy, 0), "Overcharge must not reveal enemies in fog");

            for (int i = Ticks(6.0); i > 0 && combo.Stage != ThunderComboStage.Flight; i--)
            {
                combo.nextLightning = 100f;
                navSim.Step();
            }
            Assert.AreEqual(ThunderComboStage.Flight, combo.Stage);
            combo.nextLightning = 100f;

            Assert.IsTrue(combo.Hidden);
            Assert.IsFalse(zen.RevealsOwnerToEnemies, "Zenitsu is not revealed while hovering in Flight");
            Assert.AreEqual(0f, navSim.GetUnitVision(zen).MaxRadius, "Flying Zenitsu grants no vision from sky");
            Assert.IsFalse(navSim.HasTeamEnemyFogVision(0));
            Assert.IsFalse(navSim.IsVisibleToTeam(enemy, 0), "Flight must not reveal enemies in fog");

            // G-Q dash reveals Zenitsu on the map / through fog of war to enemies (while keeping 3D model hidden as lightning ball).
            Assert.IsTrue(navSim.Apply(zen, Order.CastLine(0, nav.CellCenter(43, 5), 0f)));
            for (int i = Ticks(2.0); i > 0 && combo.Stage != ThunderComboStage.Dash; i--)
            {
                combo.nextLightning = 100f;
                navSim.Step();
            }
            Assert.AreEqual(ThunderComboStage.Dash, combo.Stage);
            Assert.IsTrue(combo.Hidden, "Zenitsu 3D model stays hidden during G-Q");
            Assert.IsTrue(zen.RevealsOwnerToEnemies, "Zenitsu reveals himself to enemies while flying in G-Q");
            Assert.IsTrue(navSim.IsVisibleToTeam(zen, 1), "Enemy sees Zenitsu on map/through fog during G-Q dash");
            Assert.IsTrue(combo.IsExcludedFromCaptureZone(zen), "Zenitsu stays excluded from capture zone during G-Q");
            Assert.IsFalse(navSim.IsVisibleToTeam(ally, 1));
        }

        [Test]
        public void ComboLightnings_DamageAndStunAllies_WhileChargeAndBlastStayEnemyOnly()
        {
            var ally = sim.Spawn(0, caster.Position + new Vector2(120f, 0f), 100000f, 350f, Loadouts.Ikki);
            var protectedAlly = sim.Spawn(0, Vector2.Zero, 100000f, 350f, Loadouts.Ikki);
            sim.ApplyModifier<ProtectionModifier>(protectedAlly, protectedAlly, 60f);

            // Charge pulses and Overcharge blast must NOT hit allies (defer ambient charge lightnings during the pulse check).
            Start();
            G.nextLightning = 10f;
            Run(2.9);
            Assert.AreEqual(ally.MaxHealth, ally.Health, 1e-3f, "Charge pulses must not damage allies");
            Assert.IsFalse(ally.IsStunned);

            // Move ally far away during Overcharge transition so the first ambient lightning doesn't skew blast check.
            ally.Position = new Vector2(200f, 0f);
            float hpBeforeBlast = ally.Health;
            Until(ThunderComboStage.Overcharge);
            // If no lightning landed on ally at Overcharge tick, blast alone must not have hit them.
            bool hitByInitialLightning = G.LightningPositions.Any(p => Vector2.Distance(p, ally.Position) <= G.LightningRadius);
            if (!hitByInitialLightning)
                Assert.AreEqual(hpBeforeBlast, ally.Health, 1e-3f, "Overcharge blast must not damage allies");

            // Place ally and protectedAlly right on the next ambient lightning strike positions -> ally takes damage & stun, protectedAlly and caster stay untouched.
            float allyBefore = ally.Health;
            float casterBefore = caster.Health;
            bool struckAlly = false;
            for (int step = 0; step < Ticks(25.0) && !struckAlly; step++)
            {
                sim.Step();
                if (G.LightningPositions.Count > 0)
                {
                    // Move ally into active strike zone (center of arena) so a deterministic strike hits them.
                    ally.Position = G.LightningPositions[0];
                    protectedAlly.Position = G.LightningPositions[0];
                    if (ally.Health < allyBefore - 1f)
                        struckAlly = true;
                }
            }
            // One more sweep with ally already positioned at a known strike spot.
            if (!struckAlly)
            {
                for (int step = 0; step < Ticks(2.0) && !struckAlly; step++)
                {
                    sim.Step();
                    if (ally.Health < allyBefore - 1f)
                        struckAlly = true;
                }
            }

            Assert.IsTrue(struckAlly, "Ambient Zenitsu combo lightnings must damage allies");
            Assert.IsFalse(ally.IsStunned, "Ambient Zenitsu combo lightnings must not stun hit units");
            Assert.AreEqual(protectedAlly.MaxHealth, protectedAlly.Health, 1e-3f, "Protected ally must be spared by combo lightnings");
            Assert.AreEqual(casterBefore, caster.Health, 1e-3f, "Zenitsu himself must not be hit by his own combo lightnings");
        }

        [Test]
        public void ChargeLightnings_StartGraduallyAndRampUpToSteady01sCadence()
        {
            Start();
            Assert.AreEqual(-1, G.LastLightningTick, "Lightnings must not fire instantaneously on cast start");

            var chargeStrikeTicks = new List<long>();
            var chargeCounts = new List<int>();
            long lastSeen = -1;
            while (G.Stage == ThunderComboStage.Charging)
            {
                sim.Step();
                if (G.Stage == ThunderComboStage.Charging && G.LastLightningTick > lastSeen)
                {
                    lastSeen = G.LastLightningTick;
                    chargeStrikeTicks.Add(lastSeen);
                    chargeCounts.Add(G.LightningPositions.Count);
                }
            }

            Assert.AreEqual(ThunderComboStage.Overcharge, G.Stage);
            Assert.GreaterOrEqual(chargeStrikeTicks.Count, 5, "Multiple lightning waves should build up across the 3 s charge");
            Assert.AreEqual(1, chargeCounts[0], "Early charge waves should start with single lightning bolts");
            long firstGap = chargeStrikeTicks[1] - chargeStrikeTicks[0];
            long lastGap = chargeStrikeTicks[chargeStrikeTicks.Count - 1] - chargeStrikeTicks[chargeStrikeTicks.Count - 2];
            Assert.Greater(firstGap, lastGap * 2, "Charge lightning intervals must accelerate significantly over the 3 s charge");

            // Steady state after Overcharge fires 1-2 bolts every 0.1 s (6 ticks).
            long prevSteady = G.LastLightningTick;
            int steadyWaves = 0;
            for (int i = 0; i < Ticks(0.6); i++)
            {
                sim.Step();
                if (G.LastLightningTick > prevSteady)
                {
                    Assert.AreEqual(Ticks(0.1), G.LastLightningTick - prevSteady, "Steady-state lightning interval must be 0.1 s");
                    Assert.That(G.LightningPositions.Count, Is.InRange(1, 2));
                    prevSteady = G.LastLightningTick;
                    steadyWaves++;
                }
            }
            Assert.GreaterOrEqual(steadyWaves, 5);
        }

        [TestCase(true, Description = "Final G-Q dash (EndAfterDash) landing next to a disconnected ZoneArena island")]
        [TestCase(false, Description = "Mid-dash flight expiry while passing over a disconnected ZoneArena island")]
        public void ComboDash_WithDisconnectedArenaIslands_SettlesBackToLaunchComponent_AndNeverTraps(bool finalDash)
        {
            const int w = 32, h = 16;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            // Main walkable arena on the west half (cols 2..13, rows 2..13).
            for (int r = 2; r <= 13; r++)
            for (int c = 2; c <= 13; c++)
            {
                flags[r * w + c] = MapNavGrid.NavWalkable;
                zones[r * w + c] = MapNavGrid.ZoneArena;
            }
            // Disconnected ZoneArena island on the far east edge (cols 27..30, rows 6..9) and right at bbox center (cols 16..18, rows 7..8).
            for (int r = 6; r <= 9; r++)
            for (int c = 27; c <= 30; c++)
            {
                flags[r * w + c] = MapNavGrid.NavWalkable;
                zones[r * w + c] = MapNavGrid.ZoneArena;
            }
            for (int r = 7; r <= 8; r++)
            for (int c = 16; c <= 18; c++)
            {
                flags[r * w + c] = MapNavGrid.NavWalkable;
                zones[r * w + c] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, heights);
            var navSim = new Simulation(isAuthority: true, nav: nav);

            var spawn = nav.CellCenter(6, 7);
            ushort mainComp = nav.ComponentId(spawn.X, spawn.Y);
            ushort eastIslandComp = nav.ComponentId(nav.CellCenter(29, 7).X, nav.CellCenter(29, 7).Y);
            ushort centerIslandComp = nav.ComponentId(nav.CellCenter(17, 7).X, nav.CellCenter(17, 7).Y);
            Assert.AreNotEqual(0, mainComp);
            Assert.AreNotEqual(mainComp, eastIslandComp);
            Assert.AreNotEqual(mainComp, centerIslandComp);

            var zen = navSim.Spawn(0, spawn, 100000f, 450f, Loadouts.Zenitsu);
            var combo = ZenitsuCombo.Of(zen);
            Assert.IsTrue(navSim.Apply(zen, Order.Cast(9, spawn + East)));
            for (int i = Ticks(12); i > 0 && combo.Stage != ThunderComboStage.Flight; i--) navSim.Step();
            Assert.AreEqual(ThunderComboStage.Flight, combo.Stage);

            // Even while hovering in Flight, arenaCenter must stay in mainComp (not centerIslandComp).
            Assert.AreEqual(mainComp, nav.ComponentId(zen.Position.X, zen.Position.Y),
                "Hover anchor must stay on the launch component rather than a disconnected island near bbox center.");

            // Burn flight down so either EndAfterDash triggers (< 3s) or FlightRemaining expires mid-dash (~3.85s -> ~0.85s left after -3s).
            double burn = finalDash ? 28.5 : 26.15;
            for (int i = Ticks(burn); i > 0; i--) navSim.Step();
            Assert.AreEqual(ThunderComboStage.Flight, combo.Stage);

            var aim = nav.CellCenter(15, 7);
            Assert.IsTrue(navSim.Apply(zen, Order.CastLine(0, aim, 0f)));
            Assert.AreEqual(finalDash, combo.EndAfterDash);

            for (int i = Ticks(6); i > 0 && combo.Stage != ThunderComboStage.None; i--) navSim.Step();
            Assert.AreEqual(ThunderComboStage.None, combo.Stage);
            Assert.IsTrue(nav.IsWalkablePoint(zen.Position.X, zen.Position.Y), "Landing position must be walkable.");
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(zen.Position.X, zen.Position.Y));
            Assert.AreEqual(mainComp, nav.ComponentId(zen.Position.X, zen.Position.Y),
                "Zenitsu must settle back onto LaunchOrigin's connected component, never a disconnected island.");

            // Confirm Zenitsu can walk freely back to LaunchOrigin.
            Assert.IsTrue(navSim.Apply(zen, Order.Move(spawn)));
            for (int i = Ticks(6); i > 0 && zen.MoveTarget.HasValue; i--) navSim.Step();
            Assert.IsNull(zen.MoveTarget, "Zenitsu must be able to walk back to LaunchOrigin after G-Q.");
            Assert.LessOrEqual(Vector2.Distance(zen.Position, spawn), 8f);
        }

        [Test]
        public void LostDashDuringDashStage_RecoversInsteadOfFreezing()
        {
            Fly();
            Assert.IsTrue(sim.Apply(caster, Order.CastLine(0, Vector2.Zero, 0f)));
            Until(ThunderComboStage.Dash);
            Assert.IsNotNull(caster.Dash);

            // Simulate an unexpected dash loss without OnDashFinish.
            caster.Dash = null;
            sim.Step();
            Assert.AreEqual(ThunderComboStage.Return, G.Stage);
            Until(ThunderComboStage.Flight);
            Assert.IsTrue(G.Ready, "Zenitsu must recover back to Flight ready state instead of staying frozen in Dash.");
        }

        [Test]
        public void ComboLightnings_GuaranteeHeroStrikeAfterOneSecondWithoutHeroHit_RespectsProtectionZoneAndSnapshots()
        {
            var victim = Enemy(new Vector2(1380f, 0f));
            var protectedEnemy = Enemy(new Vector2(-1380f, 0f));
            sim.ApplyModifier<ProtectionModifier>(protectedEnemy, protectedEnemy, 60f);
            var outOfZone = Enemy(new Vector2(1700f, 0f));

            Fly();
            Assert.AreEqual(1.0f, G.LightningPityInterval, 1e-4f);

            float prevHp = victim.Health;
            float casterHp = caster.Health;
            int hitCount = 0;
            int ticksSinceHit = 0;
            int maxDryTicks = 0;
            int totalTicks = Ticks(4.5);

            for (int t = 0; t < totalTicks; t++)
            {
                if (t == Ticks(0.55))
                {
                    var snap = Snapshot(sim);
                    var resumed = Restore(snap);
                    CollectionAssert.AreEqual(snap, Snapshot(resumed), "Snapshot must round-trip lightning pity timer cleanly");
                    for (int k = 0; k < Ticks(1.2); k++)
                    {
                        sim.Step();
                        resumed.Step();
                        t++;
                        if (victim.Health < prevHp - 1e-2f)
                        {
                            hitCount++;
                            if (ticksSinceHit > maxDryTicks) maxDryTicks = ticksSinceHit;
                            ticksSinceHit = 0;
                            prevHp = victim.Health;
                        }
                        else ticksSinceHit++;
                    }
                    Assert.AreEqual(victim.Health, resumed.GetUnit(victim.Id).Health, 1e-2f,
                        "Resumed snapshot must deal identical guaranteed-lightning damage");
                    var resumedG = ZenitsuCombo.Of(resumed.GetUnit(caster.Id));
                    CollectionAssert.AreEqual(G.LightningPositions, resumedG.LightningPositions,
                        "Resumed snapshot must produce identical guaranteed-lightning positions");
                    continue;
                }

                sim.Step();
                if (victim.Health < prevHp - 1e-2f)
                {
                    hitCount++;
                    if (ticksSinceHit > maxDryTicks) maxDryTicks = ticksSinceHit;
                    ticksSinceHit = 0;
                    prevHp = victim.Health;
                }
                else ticksSinceHit++;
            }
            if (ticksSinceHit > maxDryTicks) maxDryTicks = ticksSinceHit;

            Assert.GreaterOrEqual(hitCount, 4, "Guaranteed 1 s pity lightning must strike eligible hero at least ~once per second");
            Assert.LessOrEqual(maxDryTicks, Ticks(1.25), "Dry spell without a hero lightning hit must never exceed ~1.0 s + strike cadence");
            Assert.AreEqual(protectedEnemy.MaxHealth, protectedEnemy.Health, 1e-3f, "Protected hero must never be hit or targeted");
            Assert.AreEqual(outOfZone.MaxHealth, outOfZone.Health, 1e-3f, "Hero outside lightning zone must not be targeted");
            Assert.AreEqual(casterHp, caster.Health, 1e-3f, "Zenitsu himself must never be targeted by his own combo lightnings");
        }
    }
}
