using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class MasterSyncTests
    {
        [OneTimeSetUp]
        public void LoadData() => MasterSealsTests.LoadAllMasterAndHeroData();

        static byte[] Snapshot(Simulation sim, bool includeHistory = true)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w, includeHistory);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using var r = new BinaryReader(new MemoryStream(bytes));
            sim.ReadState(r);
        }

        [Test]
        public void InputPacket_RoundTripsForMasterFlag_AcrossAllOrderKinds()
        {
            var frames = new List<InputFrame>
            {
                new InputFrame(1, Order.Move(new Vector2(100f, -200f)).WithMaster(), 10.5),
                new InputFrame(2, Order.AttackMove(new Vector2(300f, 400f)).WithMaster(), 11.5),
                new InputFrame(3, Order.Cast(4, new Vector2(500f, 600f)).WithMaster(), 12.5),
                new InputFrame(4, Order.CastOn(2, 7, new Vector2(-50f, 25f)).WithMaster(), 13.5),
                new InputFrame(5, Order.CastLine(0, new Vector2(10f, 20f), 1.25f).WithMaster(), 14.5),
                new InputFrame(6, Order.Cast(1, new Vector2(99f, 88f)), 15.5),
            };
            var bytes = InputPacket.Write(frames);
            var decoded = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(bytes, decoded));
            Assert.AreEqual(frames.Count, decoded.Count);
            for (int i = 0; i < frames.Count; i++)
            {
                Assert.AreEqual(frames[i].Order.Kind, decoded[i].Order.Kind);
                Assert.AreEqual(frames[i].Order.ForMaster, decoded[i].Order.ForMaster);
                Assert.AreEqual(frames[i].Order.AbilityIndex, decoded[i].Order.AbilityIndex);
                Assert.AreEqual(frames[i].Order.TargetUnitId, decoded[i].Order.TargetUnitId);
                Assert.AreEqual(frames[i].Order.Point, decoded[i].Order.Point);
                Assert.AreEqual(frames[i].Order.Angle, decoded[i].Order.Angle, 1e-5f);
            }
        }

        [Test]
        public void Snapshot_RoundTripsActiveMastersHeraclesCurvingProjectilesJuggleAndDecoy()
        {
            var server = new Simulation();
            var h0 = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var m0 = server.SpawnMaster(h0, Loadouts.Ilyasviel);
            m0.MasterUpgraded = true;

            var h1 = server.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            var m1 = server.SpawnMaster(h1, Loadouts.Len);
            m1.MasterUpgraded = true;

            var h2 = server.Spawn(0, new Vector2(0f, 800f), 2000f, 300f, Loadouts.Ikki);
            var m2 = server.SpawnMaster(h2, Loadouts.Rin);
            m2.MasterUpgraded = true;

            var h3 = server.Spawn(1, new Vector2(600f, 1600f), 2000f, 300f, Loadouts.Ikki);
            var m3 = server.SpawnMaster(h3, Loadouts.Kiritsugu);
            m3.MasterUpgraded = true;

            // Trigger HeraclesCharge (R, index 8) on m0, LenCatDash juggle on h0 from m1, RinBoundedField on m2 (around h1), KiritsuguShot on m3.
            server.Apply(h0, Order.Cast(8, new Vector2(600f, 0f)).WithMaster());
            server.Apply(h1, Order.Cast(4, Vector2.Zero).WithMaster());
            server.Apply(h1, Order.AttackMove(Vector2.Zero).WithMaster());
            server.Apply(h2, Order.Cast(4, new Vector2(500f, 200f)).WithMaster());
            server.Apply(h3, Order.Cast(4, new Vector2(0f, 1600f)).WithMaster());

            for (int i = 0; i < Ticks(0.95); i++) server.Step();

            var bytes = Snapshot(server);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror), "Full Master/Summon/Projectile/Modifier state must serialize byte-identically");

            for (int i = 0; i < 10; i++)
            {
                server.Step();
                mirror.Step();
            }
            Assert.AreEqual(server.GetUnit(m2.Id).Position.X, mirror.GetUnit(m2.Id).Position.X, 0.05f);
        }

        [Test]
        public void ClientPrediction_ForMasterSealsAndMovement_MatchesServerUnderLatency()
        {
            var server = new Simulation();
            var sHero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var sMaster = server.SpawnMaster(sHero, Loadouts.Len);
            var eHero = server.Spawn(1, new Vector2(800f, 0f), 2000f, 300f, Loadouts.Ikki);
            server.SpawnMaster(eHero, Loadouts.Rin);

            var client = new ClientPrediction();
            var queue = new ServerInputQueue();
            client.OnSnapshot(Snapshot(server, includeHistory: false), 0, sHero.Id, 0);

            const int delay = 4;
            var up = new List<(int at, byte[] pkt)>();
            var down = new List<(int at, byte[] state, uint ack)>();
            var recv = new List<InputFrame>();
            int now = 0;

            void StepLink(Order order)
            {
                now++;
                foreach (var (_, state, ack) in down.FindAll(d => d.at <= now))
                    client.OnSnapshot(state, ack, sHero.Id, now * (double)Simulation.TickDt);
                down.RemoveAll(d => d.at <= now);

                client.Remote.Advance(now * (double)Simulation.TickDt);
                client.Tick(order, now * (double)Simulation.TickDt);
                if (client.Pending.Count > 0) up.Add((now + delay, InputPacket.Write(client.Pending)));

                foreach (var (_, pkt) in up.FindAll(u => u.at <= now))
                {
                    Assert.IsTrue(InputPacket.TryRead(pkt, recv));
                    foreach (var f in recv) queue.Enqueue(f);
                }
                up.RemoveAll(u => u.at <= now);

                queue.ApplyTick(server, sHero);
                server.Step();
                if (server.Tick % SnapshotChunks.TicksPerSnapshot == 0)
                    down.Add((now + delay, Snapshot(server, includeHistory: false), queue.LastApplied));
            }

            for (int i = 0; i < 10; i++) StepLink(Order.None);

            // Cast Seal W short blink on hero via Master, summon Len cat via Master F, and walk cat to (600, 200).
            StepLink(Order.Cast(1, new Vector2(400f, 0f)).WithMaster());
            StepLink(Order.Cast(4, Vector2.Zero).WithMaster());
            StepLink(Order.Move(new Vector2(600f, 200f)).WithMaster());
            for (int i = 0; i < Ticks(1.2); i++) StepLink(Order.None);

            var cMaster = client.World.GetMaster(client.OwnUnit);
            Assert.AreEqual(sHero.Position.X, client.OwnUnit.Position.X, 0.01f);
            Assert.AreEqual(sMaster.MasterState, cMaster.MasterState);
            Assert.AreEqual(sMaster.Position.X, cMaster.Position.X, 0.05f);
            Assert.AreEqual(sMaster.Position.Y, cMaster.Position.Y, 0.05f);
        }

        [Test]
        public void NetworkSnapshot_TwoDuelistsWithMasters_FitsInSingleMtuChunk()
        {
            var sim = new Simulation();
            var h0 = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            sim.SpawnMaster(h0, Loadouts.Ilyasviel);
            var h1 = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            sim.SpawnMaster(h1, Loadouts.Len);
            sim.Step();

            var bytes = Snapshot(sim, includeHistory: false);
            var chunks = SnapshotChunks.Split(bytes, 1282 - 64);
            Assert.AreEqual(1, chunks.Count, $"2 heroes + 2 Masters should fit in 1 MTU chunk, got {bytes.Length} bytes");
        }

        [TestCase(3)] // Zenitsu E full charge
        [TestCase(7)] // Zenitsu R full knockup charge
        public void ZenitsuER_LethalHitOnActiveLen_SkipsDisplacementOnBothAuthorityAndMirror(int slot)
        {
            var server = new Simulation();
            var zen = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            zen.BaseAgility = 40f;
            var eHero = server.Spawn(1, new Vector2(1800f, 0f), 2000f, 300f, Loadouts.Ikki);
            var len = server.SpawnMaster(eHero, Loadouts.Len);
            len.MasterState = MasterState.Active;
            len.Position = new Vector2(220f, 0f);
            len.Health = 30f; // Drops to 1 HP -> enters immovable LenLastStand on hit!
            ZenitsuD.Of(zen).AddCharge(6f);

            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(Snapshot(server)))) mirror.ReadState(r);
            var mZen = mirror.GetUnit(zen.Id);
            var mLen = mirror.GetUnit(len.Id);

            var castOrder = Order.Cast(slot, new Vector2(500f, 0f));
            Assert.IsTrue(server.Apply(zen, castOrder));
            Assert.IsTrue(mirror.Apply(mZen, castOrder));
            // Step past remaining CastTime (0s for 3s E, 3s for 6s R) + dash + 0.6s ZenitsuD finisher.
            bool sawLenLastStand = false;
            for (int i = 0; i < Ticks(4.2); i++)
            {
                server.Step();
                mirror.Step();
                sawLenLastStand |= len.MasterState == MasterState.LenLastStand;
                Assert.AreEqual(ZenitsuE.Of(zen).Airborne, ZenitsuE.Of(mZen).Airborne, $"ZenitsuE.Airborne must match at step {i}");
                Assert.AreEqual(ZenitsuR.Of(zen).Stage, ZenitsuR.Of(mZen).Stage, $"ZenitsuR.Stage must match at step {i}");
                Assert.AreEqual(ZenitsuD.Of(zen).Finishing, ZenitsuD.Of(mZen).Finishing, $"ZenitsuD.Finishing must match at step {i}");
            }

            Assert.IsTrue(sawLenLastStand, "Authority Len entered LenLastStand upon lethal hit");
            Assert.IsFalse(ZenitsuE.Of(zen).OwnTarget || ZenitsuR.Of(zen).Sequencing, "Authority does not grab/launch LastStand Len");
            Assert.IsFalse(ZenitsuE.Of(mZen).OwnTarget || ZenitsuR.Of(mZen).Sequencing, "Mirror agrees and does not predict phantom grab/launch");
            if (slot == 7)
            {
                Assert.Greater(ZenitsuD.Of(zen).LastBurstTick, 0, "ZenitsuR non-launch fallback marks Len and completes finisher");
                Assert.AreEqual(ZenitsuD.Of(zen).LastBurstTick, ZenitsuD.Of(mZen).LastBurstTick);
            }
            Assert.Less(Vector2.Distance(zen.Position, mZen.Position), 0.05f, "Authority and mirror end at identical Zenitsu position");
        }

        [Test]
        public void HeraclesCharge_GrabDragAndFollowupSlam_SnapshotRoundTripIsByteIdentical()
        {
            var server = new Simulation();
            var hero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            hero.BaseStrength = 60f;
            var ilya = server.SpawnMaster(hero, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            var victim = server.Spawn(1, new Vector2(220f, 0f), 4000f, 300f, Loadouts.Ikki);
            IkkiD.Of(victim).Radius = 0f;
            var hc = HeraclesCharge.Of(ilya);

            Assert.IsTrue(server.Apply(hero, Order.Cast(8, new Vector2(800f, 0f)).WithMaster()));
            for (int i = 0; i < Ticks(hc.HoldTime + HeraclesCharge.RoarTime + 0.35); i++) server.Step();
            Assert.AreEqual(HeraclesStage.GrabDrag, hc.Stage);

            var dragBytes = Snapshot(server);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, dragBytes);
            CollectionAssert.AreEqual(dragBytes, Snapshot(mirror), "GrabDrag snapshot must round-trip byte-identically");

            for (int i = 0; i < Ticks(0.55); i++)
            {
                server.Step();
                mirror.Step();
            }
            Assert.AreEqual(HeraclesStage.FollowupSlam, hc.Stage);
            Assert.AreEqual(HeraclesStage.FollowupSlam, HeraclesCharge.Of(mirror.GetUnit(ilya.Id)).Stage);

            var followupBytes = Snapshot(server);
            Restore(mirror, followupBytes);
            CollectionAssert.AreEqual(followupBytes, Snapshot(mirror), "FollowupSlam snapshot must round-trip byte-identically");
            Assert.AreEqual(victim.Health, mirror.GetUnit(victim.Id).Health, 0.05f);
        }

        [Test]
        public void RinF_BreachedSectors_SnapshotRoundTripIsByteIdentical()
        {
            var server = new Simulation();
            var hero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            IkkiD.Of(hero).Radius = 0f;
            var rin = server.SpawnMaster(hero, Loadouts.Rin);
            var enemy = server.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Ikki);
            IkkiD.Of(enemy).Radius = 0f;

            var field = RinBoundedField.Of(rin);
            Assert.IsTrue(server.Apply(hero, Order.Cast(4, new Vector2(500f, 0f)).WithMaster()));
            for (int i = 0; i < Ticks(field.CastTime + 0.03); i++) server.Step();

            server.StartDash(enemy, null, new Vector2(1300f, 0f), 2400f,
                new DashParams { Duration = 0.35f, Level = 3, HitRadius = 64f, CollisionRadius = 64f });
            for (int i = 0; i < Ticks(0.30); i++) server.Step();

            Assert.AreNotEqual(0, field.BreachedSectors);
            var bytes = Snapshot(server);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror), "RinBoundedField BreachedSectors snapshot must round-trip byte-identically");
            Assert.AreEqual(field.BreachedSectors, RinBoundedField.Of(mirror.GetUnit(rin.Id)).BreachedSectors);
        }

        [Test]
        public void PlayableMasters_DarkSakuraAndAllMasters_SpawnCastSealsAndRoundTripSnapshot()
        {
            Assert.Contains(Loadouts.DarkSakura, (System.Collections.ICollection)Loadouts.PlayableMasters);
            Assert.IsTrue(Loadouts.IsMaster(Loadouts.DarkSakura));
            byte wire = Loadouts.WireIdOf(Loadouts.DarkSakura);
            Assert.AreNotEqual(Loadouts.WireIdCustomString, wire);
            Assert.AreEqual(Loadouts.DarkSakura, Loadouts.FromWireId(wire));

            var slots = Loadouts.Slots(Loadouts.DarkSakura);
            Assert.AreEqual(4, slots[4], "Dark Sakura F maps to DarkSakuraShadowGiant at ability index 4");

            // Snapshot round-trip during DarkSakuraShadowGiant windup and post-slam linger.
            {
                var server = new Simulation();
                var hero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
                var sakura = server.SpawnMaster(hero, Loadouts.DarkSakura);
                var giant = DarkSakuraShadowGiant.Of(sakura);
                Assert.IsNotNull(giant);
                Assert.IsTrue(server.Apply(hero, Order.Cast(4, new Vector2(450f, 0f)).WithMaster()));
                for (int i = 0; i < Ticks(giant.CastTime + 0.45); i++) server.Step();
                Assert.IsTrue(giant.GiantActive);
                Assert.IsFalse(giant.SlamDone);

                var windupBytes = Snapshot(server);
                var mirror = new Simulation(isAuthority: false);
                Restore(mirror, windupBytes);
                CollectionAssert.AreEqual(windupBytes, Snapshot(mirror), "DarkSakuraShadowGiant windup snapshot must round-trip byte-identically");
                var mGiant = DarkSakuraShadowGiant.Of(mirror.GetUnit(sakura.Id));
                Assert.IsTrue(mGiant.GiantActive);
                Assert.AreEqual(giant.GiantElapsed, mGiant.GiantElapsed, 1e-4f);

                for (int i = 0; i < Ticks(giant.SlamDelay); i++)
                {
                    server.Step();
                    mirror.Step();
                }
                Assert.IsTrue(giant.SlamDone);
                Assert.IsTrue(mGiant.SlamDone);
                var postBytes = Snapshot(server);
                Restore(mirror, postBytes);
                CollectionAssert.AreEqual(postBytes, Snapshot(mirror), "DarkSakuraShadowGiant post-slam snapshot must round-trip byte-identically");
            }

            foreach (var masterLoadout in Loadouts.PlayableMasters)
            {
                var server = new Simulation();
                var hero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
                var master = server.SpawnMaster(hero, masterLoadout);
                Assert.AreEqual(masterLoadout, master.Loadout);
                Assert.AreEqual(MasterCore.IsUpgradedByDefault(masterLoadout), master.MasterUpgraded);
                Assert.AreEqual(MasterCore.MaxManaForRound(masterLoadout, 1, master.MasterUpgraded), master.MasterMaxMana);

                // Cast Seal W short blink (ability index 1) on every playable master.
                Assert.IsTrue(server.Apply(hero, Order.Cast(1, new Vector2(400f, 0f)).WithMaster()),
                    $"{masterLoadout} must be able to cast Seal W");
                server.Step();

                var bytes = Snapshot(server);
                var mirror = new Simulation(isAuthority: false);
                Restore(mirror, bytes);
                CollectionAssert.AreEqual(bytes, Snapshot(mirror), $"{masterLoadout} snapshot must round-trip byte-identically");
                var mMaster = mirror.GetUnit(master.Id);
                Assert.AreEqual(masterLoadout, mMaster.Loadout);
                Assert.AreEqual(master.MasterMana, mMaster.MasterMana);
            }
        }

        [Test]
        public void DarkSakuraR_Corruption_CompanionInputPacketAndSnapshotRoundTrip()
        {
            // 1. InputPacket round-trip for ForCompanion orders (Move, Cast, Stop) alongside normal orders.
            var frames = new System.Collections.Generic.List<InputFrame>
            {
                new InputFrame(1u, Order.Move(new Vector2(120f, -45f)).WithCompanion(), 10),
                new InputFrame(2u, Order.Cast(0, new Vector2(340f, 80f)).WithCompanion(), 11),
                new InputFrame(3u, Order.Stop().WithCompanion(), 12),
                new InputFrame(4u, Order.Cast(8, new Vector2(200f, 0f)).WithMaster(), 13),
            };
            var packet = InputPacket.Write(frames);
            var parsed = new System.Collections.Generic.List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(packet, parsed), "ForCompanion InputPacket must decode cleanly");
            Assert.AreEqual(frames.Count, parsed.Count);
            for (int i = 0; i < frames.Count; i++)
            {
                Assert.AreEqual(frames[i].Order.Kind, parsed[i].Order.Kind);
                Assert.AreEqual(frames[i].Order.ForMaster, parsed[i].Order.ForMaster);
                Assert.AreEqual(frames[i].Order.ForCompanion, parsed[i].Order.ForCompanion);
                Assert.AreEqual(frames[i].Order.AbilityIndex, parsed[i].Order.AbilityIndex);
            }

            // 2. Snapshot round-trip for soul capture AND active decaying corrupted hero!
            var server = new Simulation();
            var hero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var sakura = server.SpawnMaster(hero, Loadouts.DarkSakura);
            var enemy = server.Spawn(1, new Vector2(400f, 0f), 1600f, 340f, Loadouts.Ricardo);
            server.ApplyDamage(hero, enemy, 5000f);

            var corr = DarkSakuraCorruption.Of(sakura);
            Assert.IsTrue(corr.HasSoulCharge);
            Assert.AreEqual(Loadouts.Ricardo, corr.CapturedLoadout);

            var capturedBytes = Snapshot(server);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, capturedBytes);
            CollectionAssert.AreEqual(capturedBytes, Snapshot(mirror), "Stored Dark Sakura soul snapshot must round-trip byte-identically");
            var mCorr = DarkSakuraCorruption.Of(mirror.GetUnit(sakura.Id));
            Assert.IsTrue(mCorr.HasSoulCharge);
            Assert.AreEqual(Loadouts.Ricardo, mCorr.CapturedLoadout);

            // Cast R -> active Corrupted Ricardo on field -> round-trip snapshot byte-identically!
            Assert.IsTrue(server.Apply(hero, Order.Cast(8, new Vector2(300f, 0f)).WithMaster()));
            for (int i = 0; i < Ticks(corr.CastTime + 0.50); i++) server.Step();

            var summon = server.GetControlledCompanion(hero);
            Assert.IsNotNull(summon);
            Assert.IsTrue(summon.IsCorruptedHero);
            var activeBytes = Snapshot(server);
            Restore(mirror, activeBytes);
            CollectionAssert.AreEqual(activeBytes, Snapshot(mirror), "Active Corrupted Hero snapshot must round-trip byte-identically");
            var mSummon = mirror.GetControlledCompanion(mirror.GetUnit(hero.Id));
            Assert.IsNotNull(mSummon);
            Assert.AreEqual(Loadouts.Ricardo, mSummon.Loadout);
            Assert.IsTrue(mSummon.IsCorruptedHero);
            Assert.AreEqual(summon.Health, mSummon.Health, 0.01f);
        }
    }
}
