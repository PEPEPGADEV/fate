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
            Assert.AreEqual(4, slots[4], "Dark Sakura F (Shadow Giant) is at ability index 4");
            Assert.AreEqual(8, slots[5], "Dark Sakura R maps to DarkSakuraDevourCorpse at ability index 8");

            // Snapshot round-trip during DarkSakuraDevourCorpse pull cast, Stage 2 Shadow Giant F,
            // Stage 5 Angra Mainyu mid-absorption pull, post-absorption empowerment, and boss kill reward!
            {
                var server = new Simulation();
                var hero = server.Spawn(0, new Vector2(-600f, 0f), 2000f, 300f, Loadouts.Ikki);
                var sakura = server.SpawnMaster(hero, Loadouts.DarkSakura);
                var killer = server.Spawn(1, new Vector2(600f, 0f), 2000f, 300f, Loadouts.Zenitsu);
                server.SpawnMaster(killer, Loadouts.Rin);
                var mirror = new Simulation(isAuthority: false);
                var initBytes = Snapshot(server);
                Restore(mirror, initBytes);
                CollectionAssert.AreEqual(initBytes, Snapshot(mirror), "Fresh Dark Sakura Stage 1 snapshot must round-trip byte-identically");
                Assert.AreEqual(1, server.Rounds.AngraMainyu.SakuraStage);
                Assert.AreEqual(1, mirror.Rounds.AngraMainyu.SakuraStage);
                Assert.AreEqual(5, sakura.MasterMaxMana);
                var enemy = server.Spawn(1, new Vector2(-240f, 0f), 1800f, 300f, Loadouts.Ricardo);
                server.ApplyDamage(hero, enemy, 5000f);
                var devour = DarkSakuraDevourCorpse.Of(sakura);
                Assert.IsNotNull(devour);
                hero.Health = 800f;
                sakura.MasterMana = 0;

                Assert.IsTrue(server.Apply(hero, Order.Cast(8, enemy.Position).WithMaster()));
                for (int i = 0; i < Ticks(0.45); i++) server.Step();
                Assert.AreEqual(enemy.Id, devour.TargetCorpseUnitId);

                var pullBytes = Snapshot(server);
                Restore(mirror, pullBytes);
                CollectionAssert.AreEqual(pullBytes, Snapshot(mirror), "DarkSakuraDevourCorpse mid-pull snapshot must round-trip byte-identically");
                var mDevour = DarkSakuraDevourCorpse.Of(mirror.GetUnit(sakura.Id));
                Assert.AreEqual(enemy.Id, mDevour.TargetCorpseUnitId);

                for (int i = 0; i < Ticks(devour.CastTime); i++) server.Step();
                Assert.IsTrue(enemy.CorpseDevoured);
                Assert.IsNotNull(DarkSakuraDevourHealModifier.Of(hero));

                var postBytes = Snapshot(server);
                Restore(mirror, postBytes);
                CollectionAssert.AreEqual(postBytes, Snapshot(mirror), "Post-devour CorpseDevoured + HoT + SakuraStage snapshot must round-trip byte-identically");
                Assert.IsTrue(mirror.GetUnit(enemy.Id).CorpseDevoured);
                Assert.IsNotNull(DarkSakuraDevourHealModifier.Of(mirror.GetUnit(hero.Id)));
                Assert.AreEqual(server.Rounds.AngraMainyu.SharedSakuraDamage, mirror.Rounds.AngraMainyu.SharedSakuraDamage, 1e-3f);
                Assert.AreEqual(1, mirror.Rounds.AngraMainyu.SakuraCount, "Mirror must derive SakuraCount from synced Master units");
                Assert.AreEqual(server.Rounds.AngraMainyu.NextStageThreshold, mirror.Rounds.AngraMainyu.NextStageThreshold, 1e-3f);

                // Stage 2 unlocks Shadow Giant F: verify mid-windup snapshot round-trip!
                server.AddSakuraStageDamage(server.Rounds.AngraMainyu.StageThreshold(2) - server.Rounds.AngraMainyu.SharedSakuraDamage, sakura);
                Assert.AreEqual(2, server.Rounds.AngraMainyu.SakuraStage);
                var giant = DarkSakuraShadowGiant.Of(sakura);
                Assert.IsNotNull(giant);
                Assert.IsTrue(server.IsSlotVisible(sakura, 4));
                Assert.IsTrue(server.Apply(hero, Order.Cast(4, hero.Position + new Vector2(280f, 0f)).WithMaster()));
                for (int i = 0; i < Ticks(giant.CastTime + 0.35); i++) server.Step();
                Assert.IsTrue(giant.GiantActive);
                var giantBytes = Snapshot(server);
                Restore(mirror, giantBytes);
                CollectionAssert.AreEqual(giantBytes, Snapshot(mirror), "DarkSakuraShadowGiant active windup snapshot must round-trip byte-identically");
                Assert.IsTrue(DarkSakuraShadowGiant.Of(mirror.GetUnit(sakura.Id)).GiantActive);

                // Stage 3 swaps R to DarkSakuraCorruption (direct corpse raise + devour):
                // verify mid-cast and post-raise snapshot round-trips byte-identically!
                server.AddSakuraStageDamage(server.Rounds.AngraMainyu.StageThreshold(3) - server.Rounds.AngraMainyu.SharedSakuraDamage, sakura);
                Assert.AreEqual(3, server.Rounds.AngraMainyu.SakuraStage);
                var corr = DarkSakuraCorruption.Of(sakura);
                Assert.IsNotNull(corr);
                Assert.AreSame(corr, server.ActiveForm(sakura, 8));
                var nearEnemy = server.Spawn(1, hero.Position + new Vector2(300f, 0f), 2100f, 300f, Loadouts.MetalBat);
                server.ApplyDamage(hero, nearEnemy, 5000f);
                Assert.IsTrue(server.Apply(hero, Order.Cast(8, nearEnemy.Position).WithMaster()));
                for (int i = 0; i < Ticks(0.40); i++) server.Step();
                Assert.AreEqual(nearEnemy.Id, corr.PendingCorpseUnitId);
                var raiseCastBytes = Snapshot(server);
                Restore(mirror, raiseCastBytes);
                CollectionAssert.AreEqual(raiseCastBytes, Snapshot(mirror), "Stage 3 DarkSakuraCorruption mid-cast snapshot must round-trip byte-identically");
                Assert.AreEqual(nearEnemy.Id, DarkSakuraCorruption.Of(mirror.GetUnit(sakura.Id)).PendingCorpseUnitId);

                for (int i = 0; i < Ticks(corr.CastTime); i++) server.Step();
                Assert.IsTrue(nearEnemy.CorpseDevoured);
                Assert.IsNotNull(corr.GetActiveSummon(server));
                var raisePostBytes = Snapshot(server);
                Restore(mirror, raisePostBytes);
                CollectionAssert.AreEqual(raisePostBytes, Snapshot(mirror), "Stage 3 DarkSakuraCorruption post-raise + devour snapshot must round-trip byte-identically");
                Assert.IsTrue(mirror.GetUnit(nearEnemy.Id).CorpseDevoured);
                Assert.AreEqual(corr.SummonedUnitId, DarkSakuraCorruption.Of(mirror.GetUnit(sakura.Id)).SummonedUnitId);

                // Stage 4 unlocks Crest Worm lethal-save morph: verify mid-worm modifier + passive cooldown round-trip byte-identically!
                server.AddSakuraStageDamage(server.Rounds.AngraMainyu.StageThreshold(4) - server.Rounds.AngraMainyu.SharedSakuraDamage, sakura);
                Assert.AreEqual(4, server.Rounds.AngraMainyu.SakuraStage);
                var sakuraProv = DarkSakuraProvisionPassive.Of(sakura);
                Assert.IsNotNull(sakuraProv);
                server.ApplyDamage(killer, hero, hero.MaxHealth * 2f);
                Assert.IsTrue(hero.IsAlive);
                Assert.AreEqual(1f, hero.Health, 1e-3f);
                Assert.IsNotNull(DarkSakuraCrestWormModifier.Of(hero));
                for (int i = 0; i < Ticks(0.25); i++) server.Step();
                var wormBytes = Snapshot(server);
                Restore(mirror, wormBytes);
                CollectionAssert.AreEqual(wormBytes, Snapshot(mirror), "Stage 4 DarkSakuraCrestWormModifier snapshot must round-trip byte-identically");
                var mWorm = DarkSakuraCrestWormModifier.Of(mirror.GetUnit(hero.Id));
                Assert.IsNotNull(mWorm);
                Assert.IsTrue(mWorm.IsInvulnerable);
                Assert.AreEqual(sakuraProv.CooldownRemaining, DarkSakuraProvisionPassive.Of(mirror.GetUnit(sakura.Id)).CooldownRemaining, 1e-3f);
                for (int i = 0; i < Ticks(sakuraProv.WormDuration); i++) server.Step();
                Assert.IsNull(DarkSakuraCrestWormModifier.Of(hero));
                Assert.IsTrue(hero.IsAlive);

                // Trigger Stage 5 Angra Mainyu event in bare sandbox and verify mid-absorption pull + post-absorption + kill reward snapshots!
                server.AddSakuraStageDamage(server.Rounds.AngraMainyu.StageThreshold(5) - server.Rounds.AngraMainyu.SharedSakuraDamage, sakura);
                server.StartAngraMainyuEventRound(showBriefing: false);
                for (int i = 0; i < Ticks(AngraMainyuEventState.IntroDuration + AngraMainyuEventState.AbsorbStartDelay + 0.45); i++) server.Step();
                Assert.IsTrue(server.Rounds.AngraMainyu.Active);
                Assert.IsTrue(server.Rounds.AngraMainyu.BossAlive);
                Assert.IsNotNull(AngraGrailAbsorbModifier.Of(hero), "Sakura hero must be mid-pull into Grail");

                var absorbPullBytes = Snapshot(server);
                Restore(mirror, absorbPullBytes);
                CollectionAssert.AreEqual(absorbPullBytes, Snapshot(mirror), "Mid-pull AngraGrailAbsorbModifier snapshot must round-trip byte-identically");
                Assert.IsNotNull(AngraGrailAbsorbModifier.Of(mirror.GetUnit(hero.Id)));

                // Complete absorption and verify empowered Grail snapshot round-trip!
                for (int i = 0; i < Ticks(3.0); i++) server.Step();
                Assert.IsFalse(hero.IsAlive);
                Assert.AreEqual(1, server.Rounds.AngraMainyu.AbsorbedSakuraCount);

                var angraBytes = Snapshot(server);
                Restore(mirror, angraBytes);
                CollectionAssert.AreEqual(angraBytes, Snapshot(mirror), "Empowered Angra Mainyu event snapshot must round-trip byte-identically");
                Assert.IsTrue(mirror.Rounds.AngraMainyu.Active);
                Assert.AreEqual(server.Rounds.AngraMainyu.BossUnitId, mirror.Rounds.AngraMainyu.BossUnitId);
                Assert.AreEqual(1, mirror.Rounds.AngraMainyu.AbsorbedSakuraCount);
                Assert.IsTrue(mirror.Rounds.AngraMainyu.IsHeroAbsorbed(hero.Id), "AbsorbedHeroMask must round-trip in snapshots");
                Assert.AreEqual(5, mirror.Rounds.AngraMainyu.SakuraStage);

                // Advance into Phase 3 and verify Phase3 + Phase3Elapsed + Phase3Origin + SharedDevouredCorpses round-trip byte-identically!
                Assert.IsTrue(server.SkipAngraMainyuPhase());
                Assert.IsTrue(server.SkipAngraMainyuPhase());
                for (int i = 0; i < Ticks(0.35); i++) server.Step();
                Assert.IsTrue(server.Rounds.AngraMainyu.Phase3);
                var p3Bytes = Snapshot(server);
                Restore(mirror, p3Bytes);
                CollectionAssert.AreEqual(p3Bytes, Snapshot(mirror), "Phase 3 Angra Mainyu snapshot must round-trip byte-identically");
                Assert.IsTrue(mirror.Rounds.AngraMainyu.Phase3);
                Assert.AreEqual(server.Rounds.AngraMainyu.SharedDevouredCorpses, mirror.Rounds.AngraMainyu.SharedDevouredCorpses);
                Assert.AreEqual(server.Rounds.AngraMainyu.Phase3Elapsed, mirror.Rounds.AngraMainyu.Phase3Elapsed, 1e-4f);

                // Kill Grail via Team 1 hero and verify Grail Shard reward + KillerTeam snapshot round-trip!
                var boss = server.GetUnit(server.Rounds.AngraMainyu.BossUnitId);
                server.ApplyDamage(killer, boss, boss.MaxHealth * 2f);
                server.Step();
                Assert.IsTrue(server.Rounds.AngraMainyu.BossDefeated);
                Assert.AreEqual(1, server.Rounds.AngraMainyu.KillerTeam);
                Assert.AreEqual(1, killer.GrailShards);

                var defeatedBytes = Snapshot(server);
                Restore(mirror, defeatedBytes);
                CollectionAssert.AreEqual(defeatedBytes, Snapshot(mirror), "Post-kill Angra Mainyu reward snapshot must round-trip byte-identically");
                Assert.IsTrue(mirror.Rounds.AngraMainyu.BossDefeated);
                Assert.AreEqual(1, mirror.Rounds.AngraMainyu.KillerTeam);
                Assert.AreEqual(1, mirror.GetUnit(killer.Id).GrailShards);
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
        public void CompanionInputPacket_RoundTripsForCompanionOrders()
        {
            var frames = new System.Collections.Generic.List<InputFrame>
            {
                new InputFrame(1u, Order.Move(new Vector2(120f, -45f)).WithCompanion(), 10),
                new InputFrame(2u, Order.Cast(0, new Vector2(340f, 80f)).WithCompanion(), 11),
                new InputFrame(3u, Order.Stop().WithCompanion(), 12),
                new InputFrame(4u, Order.Cast(7, new Vector2(200f, 0f)).WithMaster(), 13),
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
        }

        [Test]
        public void CorruptedHero_DecayDeathWithBufferedOrder_ClearsBufferAndRoundTripsSnapshot()
        {
            var server = new Simulation();
            var hero = server.Spawn(0, new Vector2(-400f, 0f), 2000f, 300f, Loadouts.Ikki);
            var sakura = server.SpawnMaster(hero, Loadouts.DarkSakura);
            var enemy = server.Spawn(1, new Vector2(-120f, 0f), 1800f, 300f, Loadouts.Valencina);
            server.ApplyDamage(hero, enemy, 5000f);

            server.AddSakuraStageDamage(server.Rounds.AngraMainyu.StageThreshold(3), sakura);
            var corr = DarkSakuraCorruption.Of(sakura);
            Assert.IsNotNull(corr);
            Assert.IsTrue(server.Apply(hero, Order.Cast(8, enemy.Position).WithMaster()));
            for (int i = 0; i < Ticks(corr.CastTime + 0.1); i++) server.Step();

            var summon = corr.GetActiveSummon(server);
            Assert.IsNotNull(summon);
            Assert.IsTrue(summon.IsAlive);

            // Buffer a move order on the Corrupted Hero while busy, then let decay cross 0 HP.
            summon.LockRemaining = 1f;
            Assert.IsTrue(server.Apply(hero, Order.Move(new Vector2(200f, 0f)).WithCompanion()));
            Assert.AreEqual(1, summon.BufferedOrderCount, "Corrupted Hero must buffer companion move while locked");

            summon.Health = 0.5f;
            server.Step();

            Assert.IsFalse(summon.IsAlive, "Decay must kill Corrupted Hero cleanly via ForceKill");
            Assert.AreEqual(0, summon.BufferedOrderCount, "Dead Corrupted Hero must never retain buffered orders");
            Assert.IsNull(CorruptedHeroModifier.Of(summon), "ForceKill must clean up CorruptedHeroModifier");
            Assert.AreEqual(0f, summon.LockRemaining, 1e-4f, "ForceKill must clear transient locks on death");

            var bytes = Snapshot(server, includeHistory: false);
            var mirror = new Simulation(isAuthority: false);
            Assert.DoesNotThrow(() => Restore(mirror, bytes),
                "Snapshot after Corrupted Hero decay death must not throw Bad buffered order count");
            Assert.IsFalse(mirror.GetUnit(summon.Id).IsAlive);
            Assert.AreEqual(0, mirror.GetUnit(summon.Id).BufferedOrderCount);
        }
    }
}
