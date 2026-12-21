using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class SyncTests
    {
        static byte[] Snapshot(Simulation sim)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) sim.WriteState(w);
            return stream.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        [Test]
        public void Snapshot_RoundTripsFullState()
        {
            var server = new Simulation();
            var a = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var b = server.Spawn(1, new Vector2(300f, 0f), 800f, 250f, Loadouts.Proto);
            server.Apply(a, Order.Cast(0, new Vector2(600f, 0f)));
            server.Apply(a, Order.Move(new Vector2(0f, 400f)));
            server.Apply(b, Order.Move(new Vector2(300f, 500f)));
            server.ApplyModifier<StunModifier>(b, a, 2f);
            b.TimeScale = 0.5f;
            b.SetChannelMultiplier(TimeChannel.Cooldown, 1.5f);
            for (int i = 0; i < 9; i++) server.Step();

            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(server);
            Restore(mirror, bytes);

            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var mb = mirror.GetUnit(1);
            Assert.AreEqual(1, mb.Modifiers.Count);
            Assert.AreSame(mirror.GetUnit(0), mb.Modifiers[0].Caster);
            Assert.IsNotNull(mirror.GetUnit(0).Dash);
        }

        [Test]
        public void Snapshot_RejectsGarbage()
        {
            var bytes = Snapshot(new Simulation());
            bytes[16] = 0xFF; // High byte of the unit count after tick, WTF and attack sequence: negative.
            Assert.Throws<InvalidDataException>(() => Restore(new Simulation(false), bytes));
        }

        // Simulates one client and the server with a fixed one-way delay, tick by tick, on GameNet's wire formats:
        // InputPacket up, SnapshotChunks down, each packet optionally dropped or delayed further (unreliable channel).
        // The server also has a remote unit (another player) driven directly in the test.
        internal sealed class Link
        {
            public readonly Simulation Server = new Simulation();
            public readonly ServerInputQueue Queue = new ServerInputQueue();
            public readonly ClientPrediction Client = new ClientPrediction();
            public readonly Unit ServerUnit;
            public readonly Unit ServerRemote;
            readonly int delay;
            readonly List<(int at, byte[] packet)> toServer = new List<(int, byte[])>();
            readonly List<(int at, int order, byte[] chunk, uint ack)> toClient = new List<(int, int, byte[], uint)>();
            readonly SnapshotAssembler assembler = new SnapshotAssembler();
            readonly List<InputFrame> received = new List<InputFrame>();
            int sent;

            /// <summary>Largest snapshot chunk; small values force several chunks per snapshot.</summary>
            public int ChunkSize = 1200;
            /// <summary>By link tick: drop the input packet sent then.</summary>
            public System.Func<int, bool> DropInput;
            /// <summary>By link tick and chunk index: drop that snapshot chunk.</summary>
            public System.Func<int, int, bool> DropChunk;
            /// <summary>By link tick and chunk index: extra ticks of delay for that chunk (reordering).</summary>
            public System.Func<int, int, int> ChunkDelay;
            public int SnapshotsApplied { get; private set; }
            public int Now => now;
            // Remote unit position by tick, as the server had it and as the client predicted it.
            readonly Dictionary<long, Vector2> serverRemote = new Dictionary<long, Vector2>();
            readonly Dictionary<long, Vector2> clientRemote = new Dictionary<long, Vector2>();
            int now;

            /// <param name="remoteSetup">Orders for the remote unit that the client knows from the first snapshot.</param>
            public Link(int delayTicks, System.Action<Simulation, Unit> remoteSetup = null, string loadout = Loadouts.Proto, Vector2? remoteAt = null)
            {
                delay = delayTicks;
                ServerUnit = Server.Spawn(0, Vector2.Zero, 1000f, 300f, loadout);
                ServerRemote = Server.Spawn(1, remoteAt ?? new Vector2(0f, 500f), 1000f, 300f, loadout);
                remoteSetup?.Invoke(Server, ServerRemote);
                Client.OnSnapshot(Snapshot(Server), 0, ServerUnit.Id, 0);
            }

            /// <summary>Per input seq: where the client drew the remote unit when it sent that frame.</summary>
            public readonly Dictionary<uint, Vector2> DrawnRemoteAtSend = new Dictionary<uint, Vector2>();
            /// <summary>Per server tick: where the server's hit tests saw the remote unit for the client's unit.</summary>
            public readonly Dictionary<long, (uint seq, Vector2 seen)> ServerSeenRemote = new Dictionary<long, (uint, Vector2)>();

            // Largest jump caused by applying a snapshot: 0 means prediction was exact.
            public float MaxCorrection { get; private set; }
            public float MaxRemoteCorrection { get; private set; }
            public Unit ClientRemote => Client.World.GetUnit(ServerRemote.Id);

            public void Tick(Order order)
            {
                now++;
                var arrived = toClient.FindAll(c => c.at <= now);
                toClient.RemoveAll(c => c.at <= now);
                arrived.Sort((a, b) => a.at != b.at ? a.at.CompareTo(b.at) : a.order.CompareTo(b.order));
                foreach (var (_, _, chunk, ack) in arrived)
                {
                    var state = assembler.Add(chunk);
                    if (state == null) continue;
                    var before = Client.OwnUnit.Position;
                    var remoteBefore = ClientRemote.Position;
                    if (!Client.OnSnapshot(state, ack, ServerUnit.Id, now * (double)Simulation.TickDt)) continue;
                    SnapshotsApplied++;
                    // Until a snapshot acks the first input (2 x delay ticks), each one moves the client timeline
                    // a tick ahead: the server stepped while no input had arrived yet. That is a time shift that
                    // settles the client one trip ahead of the server, not a misprediction, so it is not counted.
                    if (now <= 2 * delay + 1) continue;
                    MaxCorrection = System.Math.Max(MaxCorrection, Vector2.Distance(before, Client.OwnUnit.Position));
                    MaxRemoteCorrection = System.Math.Max(MaxRemoteCorrection, Vector2.Distance(remoteBefore, ClientRemote.Position));
                }
                // One rendered frame per tick, as the view would draw it.
                double nowSec = now * (double)Simulation.TickDt;
                Client.Remote.Advance(nowSec);
                bool drawn = Client.Remote.TryGetPosition(ServerRemote.Id, out var drawnRemote);
                var frame = Client.Tick(order, nowSec);
                if (drawn && frame.Seq != 0) DrawnRemoteAtSend[frame.Seq] = drawnRemote;
                if (Client.Pending.Count > 0 && DropInput?.Invoke(now) != true) toServer.Add((now + delay, InputPacket.Write(Client.Pending)));
                clientRemote[Client.World.Tick] = ClientRemote.Position;

                foreach (var (_, packet) in toServer.FindAll(p => p.at <= now))
                {
                    Assert.IsTrue(InputPacket.TryRead(packet, received));
                    foreach (var f in received) Queue.Enqueue(f);
                }
                toServer.RemoveAll(p => p.at <= now);
                Queue.ApplyTick(Server, ServerUnit);
                Server.Step();
                ServerSeenRemote[Server.Tick] = (Queue.LastApplied, Server.SeenPosition(ServerUnit, ServerRemote));
                serverRemote[Server.Tick] = ServerRemote.Position;
                if (Server.Tick % SnapshotChunks.TicksPerSnapshot != 0) return;
                var chunks = SnapshotChunks.Split(Snapshot(Server), ChunkSize);
                for (int i = 0; i < chunks.Count; i++)
                    if (DropChunk?.Invoke(now, i) != true)
                        toClient.Add((now + delay + (ChunkDelay?.Invoke(now, i) ?? 0), sent++, chunks[i], Queue.LastApplied));
            }

            /// <summary>Largest difference between client and server remote positions for the same tick, from a tick on.</summary>
            public float RemoteTimelineError(long fromTick)
            {
                float max = 0f;
                foreach (var kv in clientRemote)
                    if (kv.Key >= fromTick && serverRemote.TryGetValue(kv.Key, out var s))
                        max = System.Math.Max(max, Vector2.Distance(kv.Value, s));
                return max;
            }

            public long ClientTick => Client.World.Tick;

            public void Idle(int ticks)
            {
                for (int i = 0; i < ticks; i++) Tick(Order.None);
            }
        }

        [Test]
        public void Prediction_MovesInstantly_AndMatchesServerUnderLatency()
        {
            var link = new Link(delayTicks: 5);

            link.Tick(Order.Move(new Vector2(3000f, 0f)));
            Assert.AreEqual(0f, link.Client.OwnUnit.Position.X, 0.01f, "unified server timeline never speculatively moves own unit");
            Assert.AreEqual(0f, link.ServerUnit.Position.X, "server has not seen the input yet");

            link.Idle(10);
            link.Tick(Order.Cast(0, new Vector2(3000f, 0f)));
            link.Idle(Ticks(1));

            Assert.AreEqual(0f, link.MaxCorrection, 1e-4f, "unified server timeline has zero rollback corrections");
            Assert.AreEqual(link.ServerUnit.Position.X, link.Client.OwnUnit.Position.X, 0.01f);
            Assert.AreEqual(11 * PerTick(300f) + 600f, link.ServerUnit.Position.X, 0.01f, "walked 11 ticks, then dash capped at range 600");
            Assert.IsTrue(link.Client.HasMeasuredRtt, "ack-based RTT must be measured");
            Assert.That(link.Client.SmoothedRttMs, Is.InRange(140.0, 220.0), "2 x 5 ticks = ~167 ms RTT");
        }

        [Test]
        public void Prediction_RemoteUnitOnClientTimeline_ExactWhileOrdersUnchanged()
        {
            // Remote dashes, then walks on with no new orders: client renders server snapshots monotonically.
            var link = new Link(delayTicks: 5, (sim, remote) =>
                sim.IssueCast(remote, remote.Abilities[0], CastTarget.At(new Vector2(2000f, 500f))));
            link.Idle(Ticks(1));

            Assert.AreSame(link.Client.World, link.Client.Remote.World);
            Assert.Less(link.ClientTick, link.Server.Tick, "remote client renders slightly behind server");
            Assert.AreEqual(0f, link.MaxRemoteCorrection, 1e-4f);
            Assert.Less(link.RemoteTimelineError(0), 0.01f, "every rendered tick matches server state exactly");
        }

        [Test]
        public void Prediction_RemoteOrderChange_CorrectionBoundedByRoundTrip()
        {
            var link = new Link(delayTicks: 5, (sim, remote) => sim.IssueMove(remote, new Vector2(2000f, 500f)));
            link.Idle(20);
            Assert.AreEqual(0f, link.MaxRemoteCorrection, "no corrections before the turn");
            link.Server.IssueMove(link.ServerRemote, new Vector2(-2000f, 500f));
            link.Idle(40);

            // Unified server timeline never extrapolates or rolls back even when the opponent turns abruptly.
            Assert.AreEqual(0f, link.MaxRemoteCorrection, 1e-4f);
            Assert.Less(link.RemoteTimelineError(0), 0.01f, "every tick matches server exactly across enemy turns");
        }

        [Test]
        public void Prediction_CorrectedWhenServerStunsUnit()
        {
            var link = new Link(delayTicks: 3);
            link.Tick(Order.Move(new Vector2(3000f, 0f)));
            link.Idle(5);

            link.Server.ApplyModifier<StunModifier>(link.ServerUnit, null, 1f);
            link.Idle(15);

            Assert.IsTrue(link.Client.OwnUnit.IsStunned);
            Assert.AreEqual(link.ServerUnit.Position.X, link.Client.OwnUnit.Position.X, 0.01f);
        }

        [Test]
        public void SnapshotChunks_ReassembleOutOfOrder_DropOldAndDoubled()
        {
            var state = new byte[1000];
            BinaryPrimitivesWriteTick(state, 42);
            for (int i = 8; i < state.Length; i++) state[i] = (byte)i;
            var chunks = SnapshotChunks.Split(state, 300);
            Assert.AreEqual(4, chunks.Count);
            Assert.That(chunks.TrueForAll(c => c.Length <= 300));

            var a = new SnapshotAssembler();
            Assert.IsNull(a.Add(chunks[2]));
            Assert.IsNull(a.Add(chunks[0]));
            Assert.IsNull(a.Add(chunks[0]), "doubled");
            Assert.IsNull(a.Add(chunks[3]));
            CollectionAssert.AreEqual(state, a.Add(chunks[1]));
            Assert.IsNull(a.Add(chunks[1]), "already complete");

            // Overtaken snapshots still assemble; once a newer one completes, older ones are never assembled again.
            var older = new byte[1000];
            BinaryPrimitivesWriteTick(older, 41);
            Assert.IsNull(a.Add(SnapshotChunks.Split(older, 300)[0]), "older than the last completed");
            var t43 = new byte[1000];
            BinaryPrimitivesWriteTick(t43, 43);
            var t44 = new byte[400];
            BinaryPrimitivesWriteTick(t44, 44);
            var c43 = SnapshotChunks.Split(t43, 300);
            var c44 = SnapshotChunks.Split(t44, 300);
            Assert.IsNull(a.Add(c44[0]));
            Assert.IsNull(a.Add(c43[0]));
            Assert.IsNull(a.Add(c43[1]));
            Assert.IsNull(a.Add(c43[2]));
            CollectionAssert.AreEqual(t43, a.Add(c43[3]), "overtaken by 44, still assembled");
            CollectionAssert.AreEqual(t44, a.Add(c44[1]));
            Assert.IsNull(a.Add(c43[0]), "older than the last completed");

            // Beyond MaxPartial unfinished ticks the oldest is given up.
            var partialChunks = new List<byte[]>();
            for (long t = 50; t < 50 + SnapshotAssembler.MaxPartial + 1; t++)
            {
                var s = new byte[400];
                BinaryPrimitivesWriteTick(s, t);
                var c = SnapshotChunks.Split(s, 300);
                Assert.IsNull(a.Add(c[0]));
                partialChunks.Add(c[1]);
            }
            Assert.IsNull(a.Add(partialChunks[0]), "the oldest was dropped");
            Assert.IsNotNull(a.Add(partialChunks[1]));

            Assert.IsNull(a.Add(new byte[3]), "too short");
            var t45 = new byte[400];
            BinaryPrimitivesWriteTick(t45, 100);
            var bad = SnapshotChunks.Split(t45, 300)[0];
            bad[8] = 5;
            Assert.IsNull(a.Add(bad), "index past count");
            bad[8] = 0;
            bad[9] = 0;
            Assert.IsNull(a.Add(bad), "zero count");
        }

        static void BinaryPrimitivesWriteTick(byte[] state, long tick) =>
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(state, tick);

        [Test]
        public void InputPacket_RoundTripsNewestFrames_RejectsMalformed()
        {
            var frames = new List<InputFrame>();
            // Resend packets preserve the selected unit as well as the point.
            uint total = (uint)(InputPacket.MaxFrames + 6);
            for (uint s = 1; s <= total; s++) frames.Add(new InputFrame(s, Order.CastOn(1, (int)s, new Vector2(s, -s))));
            var bytes = InputPacket.Write(frames);
            var read = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(bytes, read));
            Assert.AreEqual(InputPacket.MaxFrames, read.Count, "only the newest are resent");
            Assert.AreEqual(total, read[read.Count - 1].Seq);
            Assert.AreEqual(OrderKind.Cast, read[0].Order.Kind);
            Assert.AreEqual(1, read[0].Order.AbilityIndex);
            Assert.AreEqual((int)read[0].Seq, read[0].Order.TargetUnitId);
            Assert.AreEqual(new Vector2(read[0].Seq, -read[0].Seq), read[0].Order.Point);

            Assert.IsFalse(InputPacket.TryRead(null, read));
            Assert.IsFalse(InputPacket.TryRead(new byte[0], read));
            Assert.IsFalse(InputPacket.TryRead(bytes.Take(bytes.Length - 1).ToArray(), read), "truncated");
            var tooMany = (byte[])bytes.Clone();
            tooMany[0] = InputPacket.MaxFrames + 1;
            Assert.IsFalse(InputPacket.TryRead(tooMany, read));
        }

        // The packet with a move order is lost: the next packets resend that frame, so the server still moves.
        [Test]
        public void LostInputPacket_OrderArrivesWithTheNext()
        {
            var link = new Link(delayTicks: 3);
            link.Idle(Ticks(0.5));
            int orderTick = link.Now + 1;
            link.DropInput = t => t == orderTick || t % 4 == 0;
            link.Tick(Order.Move(new Vector2(200f, 0f)));
            link.Idle(Ticks(1));
            link.DropInput = null;
            link.Idle(Ticks(0.5));

            Assert.AreEqual(200f, link.ServerUnit.Position.X, 0.01f, "the order reached the server");
            Assert.AreEqual(200f, link.Client.OwnUnit.Position.X, 0.01f);
        }

        // Snapshots split in chunks, a quarter lost, some chunks a tick or two late: stale and broken ones are skipped,
        // and since inputs all arrive, the own prediction stays exact.
        [Test]
        public void LostAndReorderedSnapshots_PredictionStaysExact()
        {
            var link = new Link(delayTicks: 3, (sim, remote) => sim.IssueMove(remote, new Vector2(3000f, 500f)))
            {
                ChunkSize = 200,
                DropChunk = (t, i) => t % 4 == 0 && i == 1,
                ChunkDelay = (t, i) => (t + i) % 3,
            };
            link.Tick(Order.Move(new Vector2(3000f, -2000f)));
            link.Idle(Ticks(2));

            Assert.Less(link.SnapshotsApplied, Ticks(2) * 3 / 4, "many were lost");
            Assert.Greater(link.SnapshotsApplied, Ticks(2) / 10, "enough got through");
            Assert.Less(link.MaxCorrection, 0.01f, "own prediction never corrected");
            Assert.Less(link.RemoteTimelineError(link.ClientTick - Ticks(0.5)), 0.01f);
        }

        [Test]
        public void ClientPrediction_IgnoresStaleSnapshot()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            var old = Snapshot(server);
            server.IssueMove(u, new Vector2(1000f, 0f));
            for (int i = 0; i < 10; i++) server.Step();
            var client = new ClientPrediction();
            Assert.IsTrue(client.OnSnapshot(Snapshot(server), 0, u.Id, 0));
            Assert.IsFalse(client.OnSnapshot(old, 0, u.Id, 0), "older tick");
            Assert.IsFalse(client.OnSnapshot(Snapshot(server), 0, u.Id, 0), "the same tick again");
            Assert.AreEqual(u.Position, client.OwnUnit.Position);
        }

        // Switching a local test hero must not transfer queued movement or casts.
        [Test]
        public void LocalTraining_SwitchesHero_DiscardsOldOrders_AndKeepsInputSequence()
        {
            var server = new Simulation();
            var home = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var enemy = server.Spawn(1, new Vector2(500f, 0f), 1000f, 300f, Loadouts.Proto);
            var client = new ClientPrediction();
            client.OnSnapshot(Snapshot(server), 0, home.Id, 0);
            var queue = new ServerInputQueue();
            var oldCast = client.Tick(Order.Cast(0, new Vector2(1000f, 0f)));
            queue.Enqueue(oldCast);
            var oldMove = client.Tick(Order.Move(new Vector2(500f, 1000f)));

            uint discarded = client.ResetControl(Snapshot(server), enemy.Id, 0);
            queue.DiscardThrough(discarded);
            queue.Enqueue(oldCast);
            queue.Enqueue(oldMove);
            queue.ApplyTick(server, enemy);
            Assert.AreEqual(0, client.PendingCount);
            Assert.AreEqual(enemy.Id, client.OwnUnitId);
            Assert.IsNull(enemy.Dash);
            Assert.IsNull(enemy.MoveTarget);
            Assert.AreEqual(oldMove.Seq, queue.LastApplied);

            var cast = client.Tick(Order.Cast(0, new Vector2(1000f, 0f)));
            Assert.Greater(cast.Seq, oldMove.Seq);
            queue.Enqueue(cast);
            queue.ApplyTick(server, enemy);
            server.Step();
            Assert.IsNotNull(enemy.Dash);
            Assert.IsNull(home.Dash);
            Assert.AreEqual(Vector2.Zero, home.Position);
            Assert.IsTrue(client.OnSnapshot(Snapshot(server), queue.LastApplied, enemy.Id, Simulation.TickDt));
            client.Remote.Advance(Simulation.TickDt);
            client.Remote.Advance(1.0);
            Assert.AreEqual(enemy.Position, client.OwnUnit.Position);
            Assert.AreEqual(0, client.PendingCount);
            Assert.IsFalse(client.OnSnapshot(Snapshot(server), 0, home.Id, Simulation.TickDt), "a delayed snapshot cannot revert control");
        }

        // An enemy spawned between network ticks is visible immediately after reset.
        [Test]
        public void LocalTraining_SpawnsBetweenSnapshots_AndCanSwitchBackDuringAnEnemyCast()
        {
            var server = new Simulation();
            var home = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var client = new ClientPrediction();
            var old = Snapshot(server);
            client.OnSnapshot(old, 0, home.Id, 0);
            var enemy = server.Spawn(1, new Vector2(500f, 0f), 1000f, 300f, Loadouts.Proto);
            client.ResetControl(Snapshot(server), enemy.Id, 0);
            Assert.AreEqual(2, client.World.Units.Count);
            Assert.AreEqual(enemy.Id, client.OwnUnitId);
            Assert.IsFalse(client.OnSnapshot(old, 0, home.Id, 0));
            server.Apply(enemy, Order.Cast(0, Vector2.Zero));
            server.Step();
            client.ResetControl(Snapshot(server), home.Id, Simulation.TickDt);
            Assert.AreEqual(home.Id, client.OwnUnitId);
            Assert.IsNotNull(server.GetUnit(enemy.Id).Dash, "switching away must not cancel the enemy's skill");
            Assert.IsNotNull(client.World.GetUnit(enemy.Id).Dash);
        }

        // Unified server timeline: lag-compensation rewind is disabled so all players share identical live hit geometry.
        [Test]
        public void LagCompensation_ServerSeesTargetWhereClientDrewIt()
        {
            var link = new Link(delayTicks: 3, (sim, remote) => sim.IssueMove(remote, new Vector2(3000f, 500f)));
            link.Tick(Order.Move(new Vector2(0f, -3000f)));
            link.Idle(Ticks(1.5));

            Assert.AreEqual(0f, link.ServerUnit.ViewLag);
            Assert.AreEqual(link.ServerRemote.Position, link.Server.SeenPosition(link.ServerUnit, link.ServerRemote));
            Assert.AreEqual(0f, link.MaxCorrection, 1e-4f);
        }

        [Test]
        public void ViewLag_ClientValueIsClamped()
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            for (int i = 0; i < Ticks(1); i++) sim.Step();
            float Lag(double viewTick)
            {
                sim.Apply(u, new InputFrame(1, Order.None, viewTick));
                return u.ViewLag;
            }
            Assert.AreEqual(0f, Lag(sim.Tick + 1 - 3));
            Assert.AreEqual(0f, Lag(0));
            Assert.AreEqual(0f, Lag(sim.Tick + 100));
            Assert.AreEqual(0f, Lag(-1));
            Assert.AreEqual(0f, Lag(double.NaN));
            Assert.AreEqual(0f, Lag(double.PositiveInfinity));
            Assert.AreEqual(0f, Lag(double.NegativeInfinity));
        }

        // A lag burst delivers several empty/continuous frames at once: ServerInputQueue drains empty heartbeats
        // immediately and coalesces consecutive identical Move bursts to the freshest target without losing Casts.
        [Test]
        public void ServerQueue_BacklogAfterBurst_Drains()
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var q = new ServerInputQueue();
            uint seq = 0;
            for (int i = 0; i < 6; i++) q.Enqueue(new InputFrame(++seq, Order.None));
            q.ApplyTick(sim, u);
            Assert.AreEqual(seq, q.LastApplied, "leading empty heartbeats drain immediately on one tick");

            // Burst of 4 Move orders followed by a Cast: Moves coalesce to the newest point on tick 1, Cast executes on tick 2.
            q.Enqueue(new InputFrame(++seq, Order.Move(new Vector2(100f, 0f))));
            q.Enqueue(new InputFrame(++seq, Order.Move(new Vector2(200f, 0f))));
            q.Enqueue(new InputFrame(++seq, Order.Move(new Vector2(300f, 0f))));
            q.Enqueue(new InputFrame(++seq, Order.Move(new Vector2(400f, 0f))));
            uint lastMoveSeq = seq;
            q.Enqueue(new InputFrame(++seq, Order.Cast(0, new Vector2(800f, 0f))));
            uint castSeq = seq;

            q.ApplyTick(sim, u);
            Assert.AreEqual(lastMoveSeq, q.LastApplied, "consecutive Moves coalesce in one tick");
            Assert.AreEqual(new Vector2(400f, 0f), u.MoveTarget);
            Assert.IsNull(u.Dash, "Cast stays on next tick and does not collide with Move");

            q.ApplyTick(sim, u);
            Assert.AreEqual(castSeq, q.LastApplied);
            Assert.IsNotNull(u.Dash, "discrete Cast is preserved after coalesced Moves");
        }

        [Test]
        public void ServerQueue_IgnoresDuplicates_DrainsBacklog()
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var q = new ServerInputQueue();

            q.Enqueue(new InputFrame(1, Order.None));
            q.Enqueue(new InputFrame(1, Order.Move(new Vector2(100f, 0f))));
            q.ApplyTick(sim, u);
            Assert.AreEqual(1u, q.LastApplied);
            Assert.IsNull(u.MoveTarget, "duplicate seq dropped");

            // Empty heartbeat frames drain completely in one tick without leaving standing queue delay.
            uint maxSeq = (uint)(ServerInputQueue.MaxQueued + 6);
            for (uint s = 2; s <= maxSeq; s++) q.Enqueue(new InputFrame(s, Order.None));
            q.ApplyTick(sim, u);
            Assert.AreEqual(maxSeq, q.LastApplied, "empty frames drain completely in one tick");
        }

        [Test]
        public void ExtremeMoveCoordinate_NeverOverflowsToNaN()
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, new Vector2(-10f, 5f), 1000f, 300f, Loadouts.Proto);
            Assert.IsTrue(sim.Apply(u, Order.Move(new Vector2(float.MaxValue, 0f))));
            for (int i = 0; i < 5; i++) sim.Step();
            Assert.IsTrue(float.IsFinite(u.Position.X) && float.IsFinite(u.Position.Y));
            Assert.IsTrue(float.IsFinite(u.Facing.X) && float.IsFinite(u.Facing.Y));
            var mirror = new Simulation(false);
            Restore(mirror, Snapshot(sim));
            Assert.AreEqual(u.Position, mirror.GetUnit(0).Position);
        }

        [Test]
        public void NetworkSnapshot_SixIdleZenitsus_FitInSingleMtuChunk()
        {
            TestData.EnsureNpcLoaded();
            var sim = new Simulation();
            for (int i = 0; i < 6; i++) sim.Spawn(i, new Vector2(i * 200f, 0f), 1000f, 320f, Loadouts.Zenitsu);
            sim.Step();

            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) sim.WriteState(w, includeHistory: false);
            var bytes = stream.ToArray();
            var chunks = SnapshotChunks.Split(bytes, 1282 - 64);
            Assert.AreEqual(1, chunks.Count, $"6 idle Zenitsus should fit in 1 MTU chunk, got {bytes.Length} bytes");
        }

        [Test]
        public void ClientPrediction_CapsPendingOnLongStall_AndServerCapsQueue()
        {
            var client = new ClientPrediction();
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            client.OnSnapshot(Snapshot(server), 0, u.Id, 0);
            client.Tick(Order.Cast(0, new Vector2(400f, 0f)));
            for (int i = 0; i < ClientPrediction.MaxPending + 50; i++)
                client.Tick(Order.Move(new Vector2(i, 0f)));
            Assert.AreEqual(ClientPrediction.MaxPending, client.PendingCount);
            Assert.AreEqual(OrderKind.Cast, client.Pending[0].Order.Kind,
                "eviction prefers continuous moves over discrete casts");

            var q = new ServerInputQueue();
            for (uint s = 1; s <= ServerInputQueue.MaxBuffer + 40; s++) q.Enqueue(new InputFrame(s, Order.None, s));
            q.Enqueue(new InputFrame((uint)(ServerInputQueue.MaxBuffer + 41), Order.None, 0));
            for (int i = 0; i < ServerInputQueue.MaxBuffer; i++) q.ApplyTick(server, u);
            Assert.AreEqual(0f, u.ViewLag);
        }

        [Test]
        public void RemoteInterpolation_SnapsTeleportsInsteadOfGliding()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation();
            server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Ikki);
            var other = server.Spawn(1, Vector2.Zero, 1000f, 300f, Loadouts.Ikki);
            server.Apply(other, Order.Cast(4, Vector2.Zero)); // Combat Boost F
            for (int i = 0; i < Ticks(2); i++) server.Step();

            var interp = new RemoteInterpolation();
            var mirror = new Simulation(false);
            bool blinked = false;
            Vector2 beforeBlink = other.Position;
            for (int t = 1; t <= 12; t++)
            {
                if (t == 6) { server.Apply(other, Order.AttackMove(new Vector2(2000f, 0f))); blinked = true; }
                server.Step();
                double now = t * (double)Simulation.TickDt;
                if (t % SnapshotChunks.TicksPerSnapshot == 0)
                {
                    var bytes = Snapshot(server);
                    Restore(mirror, bytes);
                    interp.Record(mirror, 0, now, bytes);
                }
                interp.Advance(now);
                if (blinked && interp.TryGetPosition(1, out var drawn))
                    Assert.IsTrue(drawn.X < beforeBlink.X + 10f || drawn.X > beforeBlink.X + 490f,
                        $"Blink must snap rather than glide mid-air, got X={drawn.X}");
            }
            Assert.Greater(other.Position.X, 450f, "blink actually occurred");
        }

        [Test]
        public void EventRingBuffer_DeliversAdjacentInstantCasts_Across30HzSnapshotsAndPacketLoss()
        {
            TestData.EnsureNpcLoaded();
            var link = new Link(delayTicks: 3, loadout: Loadouts.Ikki, remoteAt: new Vector2(400f, 0f));
            link.Idle(10);

            // Open Book R on remote, cast instant Book Q on one tick and immediately recast into regular Q on the next tick,
            // while dropping the next three 30 Hz snapshots (a 100 ms loss burst).
            link.Server.Apply(link.ServerRemote, Order.Cast(5, Vector2.Zero)); // Book R open
            link.Idle(1);
            int burstStart = link.Now;
            link.DropChunk = (t, _) => t >= burstStart && t <= burstStart + 6;
            link.Server.Apply(link.ServerRemote, Order.Cast(0, new Vector2(800f, 0f))); // Book Q (instant)
            link.Idle(1);
            link.Server.Apply(link.ServerRemote, Order.Cast(0, new Vector2(800f, 0f))); // Book Q recast -> Q
            var seen = new List<SimEvent>();
            uint seenId = 0;
            for (int i = 0; i < 25; i++)
            {
                if (i == 8) link.DropChunk = null;
                link.Tick(Order.None);
                foreach (var ev in link.Client.Remote.World.Events)
                    if (ev.UnitId == link.ServerRemote.Id && ev.Id > seenId) { seenId = ev.Id; seen.Add(ev); }
            }

            var castStarts = seen.Where(e => e.Kind == SimEventKind.CastStart).ToList();
            Assert.GreaterOrEqual(castStarts.Count, 2, "Both adjacent casts must arrive in Remote.World.Events despite 30 Hz snapshots and dropped packets");
            Assert.AreNotEqual(castStarts[0].AbilityIndex, castStarts[1].AbilityIndex);
            Assert.Greater(castStarts[1].Id, castStarts[0].Id);
        }

        [Test]
        public void PauseAndUnpause_ClearsPendingInputsOnSameTickPause_AndKeepsJitterDelaySmooth()
        {
            var server = new Simulation();
            var home = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var remote = server.Spawn(1, new Vector2(0f, 400f), 1000f, 300f, Loadouts.Proto);
            server.IssueMove(remote, new Vector2(2000f, 400f));

            var queue = new ServerInputQueue();
            var client = new ClientPrediction();
            double now = 0.0;
            client.OnSnapshot(Snapshot(server), 0, home.Id, now);

            for (int t = 1; t <= 10; t++)
            {
                now = t * (double)Simulation.TickDt;
                var f = client.Tick(Order.None, now);
                if (f.Seq != 0) queue.Enqueue(f);
                queue.ApplyTick(server, home);
                server.Step();
                if (t % SnapshotChunks.TicksPerSnapshot == 0)
                    client.OnSnapshot(Snapshot(server), queue.LastApplied, home.Id, now);
                client.Remote.Advance(now);
            }

            // Client queues two unacked inputs (Move + Cast) right before server pauses on the same tick.
            var fMove = client.Tick(Order.Move(new Vector2(600f, 0f)), now);
            var fCast = client.Tick(Order.Cast(0, new Vector2(900f, 0f)), now);
            queue.Enqueue(fMove);
            queue.Enqueue(fCast);
            Assert.AreEqual(2, client.PendingCount);

            server.Paused = true;
            queue.ClearPendingForPause();
            client.SetPaused(true);
            Assert.AreEqual(0, client.PendingCount, "Same-tick pause must clear unacked client inputs so they cannot fire after unpause.");

            // Hold pause for 0.35s (< 0.5s window!), then unpause and step server + client forward.
            now += 0.35;
            server.Paused = false;
            client.SetPaused(false);

            float maxSnapshotCorrection = 0f;
            for (int step = 0; step < 10; step++)
            {
                now += Simulation.TickDt;
                var f = client.Tick(Order.None, now);
                if (f.Seq != 0) queue.Enqueue(f);
                queue.ApplyTick(server, home);
                server.Step();
                if (server.Tick % SnapshotChunks.TicksPerSnapshot == 0)
                {
                    var before = client.OwnUnit.Position;
                    Assert.IsTrue(client.OnSnapshot(Snapshot(server), queue.LastApplied, home.Id, now));
                    maxSnapshotCorrection = System.Math.Max(maxSnapshotCorrection, Vector2.Distance(before, client.OwnUnit.Position));
                }
                client.Remote.Advance(now);
            }

            Assert.Less(client.Remote.DelayTicks, RemoteInterpolation.MinDelayTicks + 2.5,
                "Short match pause must not spike RemoteInterpolation.DelayTicks to MaxDelayTicks.");
            Assert.AreEqual(0f, maxSnapshotCorrection, 1e-4f,
                "Zero reconciliation jump across pause/unpause.");
            Assert.IsNull(home.Dash, "Cleared pre-pause cast must never execute after unpause.");
            Assert.IsNull(client.OwnUnit.Dash);
        }

        [Test]
        public void PauseUnpauseAndControlSwitch_NeverRewindRemoteRenderTickOrPoisonViewLag()
        {
            var server = new Simulation();
            var home = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var remote = server.Spawn(1, new Vector2(0f, 400f), 1000f, 300f, Loadouts.Proto);
            server.IssueMove(remote, new Vector2(5000f, 400f));
            var queue = new ServerInputQueue();
            var client = new ClientPrediction();
            double now = 0.0;
            client.OnSnapshot(Snapshot(server), 0, home.Id, now);
            for (int t = 1; t <= 20; t++)
            {
                now = t * (double)Simulation.TickDt;
                queue.Enqueue(client.Tick(Order.None));
                queue.ApplyTick(server, home);
                server.Step();
                if (t % SnapshotChunks.TicksPerSnapshot == 0)
                    client.OnSnapshot(Snapshot(server), queue.LastApplied, home.Id, now);
                client.Remote.Advance(now);
            }

            // Pause on even tick 20, hold 8s, unpause via SetPaused before tick 22 arrives: RenderTick & X never snap back.
            server.Paused = true; server.PauseTeam = 1;
            client.SetPaused(true, 1);
            Assert.AreEqual((sbyte)1, client.World.PauseTeam);
            Assert.AreEqual((sbyte)1, client.Remote.World.PauseTeam);
            double prePauseRenderTick = client.Remote.RenderTick;
            Assert.IsTrue(client.Remote.TryGetPosition(remote.Id, out var lastDrawn));

            now += 8.0;
            server.Paused = false; server.PauseTeam = -1;
            client.SetPaused(false);
            for (int frame = 0; frame < 12; frame++)
            {
                now += Simulation.TickDt;
                if (frame >= 2)
                {
                    queue.Enqueue(client.Tick(Order.None));
                    queue.ApplyTick(server, home);
                    server.Step();
                    if (server.Tick % SnapshotChunks.TicksPerSnapshot == 0)
                        client.OnSnapshot(Snapshot(server), queue.LastApplied, home.Id, now);
                }
                double prevTick = client.Remote.RenderTick;
                client.Remote.Advance(now);
                Assert.GreaterOrEqual(client.Remote.RenderTick, prevTick - 1e-9);
                Assert.LessOrEqual(client.Remote.RenderTick, server.Tick + 1e-9);
                Assert.IsTrue(client.Remote.TryGetPosition(remote.Id, out var curDrawn));
                Assert.GreaterOrEqual(curDrawn.X, lastDrawn.X - 0.01f);
                lastDrawn = curDrawn;
            }
            Assert.Greater(client.Remote.RenderTick, prePauseRenderTick);
            Assert.Less(client.Remote.DelayTicks, RemoteInterpolation.MinDelayTicks + 2.5);

            double preResetRenderTick = client.Remote.RenderTick;
            client.ResetControl(Snapshot(server), remote.Id, now);
            Assert.GreaterOrEqual(client.Remote.RenderTick, preResetRenderTick - 1e-9, "control switch must not rewind RenderTick");
            Assert.LessOrEqual(client.Remote.RenderTick, server.Tick + 1e-9);
            Assert.AreEqual(2, client.Remote.World.Units.Count);

            uint spoofSeq = queue.LastApplied + 1;
            queue.Enqueue(new InputFrame(spoofSeq, Order.None, server.Tick + 600));
            queue.ApplyTick(server, home);
            server.Step();
            queue.Enqueue(new InputFrame(spoofSeq + 1, Order.None, server.Tick - 4.0));
            queue.ApplyTick(server, home);
            Assert.AreEqual(0f, home.ViewLag);
        }

        [Test]
        public void Knockback_SelfKnockbackPredictsOnMirror_EnemyKnockbackStaysAuthorityOnly()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation(isAuthority: true);
            var mirror = new Simulation(isAuthority: false);
            var sVespa = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Vespa);
            var sEnemy = server.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.LiShuwen);
            Restore(mirror, Snapshot(server));
            var mVespa = mirror.GetUnit(sVespa.Id);
            var mEnemy = mirror.GetUnit(sEnemy.Id);

            // Self-knockback (target == caster, e.g. Vespa E forward step) predicts on client mirror.
            mirror.ApplyKnockback(mVespa, mVespa, Vector2.UnitX, 120f, 0.2f, isDirect: false);
            Assert.IsNotNull(mVespa.Knockback, "self-knockback must predict on client mirror");

            // Enemy knockback stays authority-only on client mirror (prevents corpse knockback / false wall-slams).
            mirror.ApplyKnockback(mEnemy, mVespa, Vector2.UnitX, 350f, 0.25f, isDirect: true);
            Assert.IsNull(mEnemy.Knockback, "enemy knockback must remain authority-only on client mirror");

            // Over a 60 Hz link, enemy knockback arrives cleanly from server and reconciles to exact landing position.
            var link = new Link(delayTicks: 3, loadout: Loadouts.LiShuwen, remoteAt: new Vector2(220f, 0f));
            link.Idle(10);
            link.Tick(Order.Cast(2, new Vector2(500f, 0f))); // Li Shuwen E
            link.Idle(Ticks(0.7));
            Assert.AreEqual(link.ServerRemote.Position.X, link.ClientRemote.Position.X, 0.05f,
                "enemy knockback landing position must match server");
            Assert.Greater(link.ServerRemote.Position.X, 400f, "server actually applied Li Shuwen E knockback");
        }

        [Test]
        public void LocalHostDirectSync_MatchesServerWithZeroPending_AndExposesAuthoritativeRemoteWorld()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation(isAuthority: true);
            var hostHero = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.LiShuwen);
            var enemy = server.Spawn(1, new Vector2(220f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            var queue = new ServerInputQueue();
            var client = new ClientPrediction();
            Assert.IsFalse(client.IsLocalHost);
            Assert.AreSame(client.Remote.World, client.RemoteWorld);

            byte[] initial = Snapshot(server);
            client.SyncLocalHost(initial, initial.Length, hostHero.Id);
            Assert.IsTrue(client.IsLocalHost);
            Assert.AreSame(client.World, client.RemoteWorld, "local host reads non-local units from authoritative World");
            Assert.AreEqual(0, client.PendingCount);

            var frame = client.CreateLocalHostFrame(Order.Cast(2, new Vector2(500f, 0f)), server.Tick);
            queue.Enqueue(frame);
            queue.ApplyTick(server, hostHero);
            server.Step();

            byte[] state = Snapshot(server);
            client.SyncLocalHost(state, state.Length, hostHero.Id);
            Assert.AreEqual(server.Tick, client.World.Tick);
            Assert.AreEqual(0, client.PendingCount);
            Assert.AreEqual(hostHero.Casting?.GetType(), client.OwnUnit.Casting?.GetType());

            // Advance until Li Shuwen E hits and knocks enemy back; host sees HP drop and knockback on the exact same tick.
            for (int i = 0; i < Ticks(0.4); i++)
            {
                queue.Enqueue(client.CreateLocalHostFrame(Order.None, server.Tick));
                queue.ApplyTick(server, hostHero);
                server.Step();
                byte[] tickBytes = Snapshot(server);
                client.SyncLocalHost(tickBytes, tickBytes.Length, hostHero.Id);
            }
            Assert.AreEqual(enemy.Health, client.RemoteWorld.GetUnit(enemy.Id).Health, 0.01f);
            Assert.AreEqual(enemy.Position.X, client.RemoteWorld.GetUnit(enemy.Id).Position.X, 0.01f);

            // ResetControl preserves IsLocalHost in local training.
            client.ResetControl(Snapshot(server), enemy.Id, 1.0);
            Assert.IsTrue(client.IsLocalHost);
            Assert.AreEqual(enemy.Id, client.OwnUnitId);
        }

        [Test]
        public void SnapshotAssembler_StaleSameTickChunk_SetsAcceptedFalse()
        {
            var sim = new Simulation();
            sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            sim.Step();
            var oldChunks = SnapshotChunks.Split(Snapshot(sim), 80);
            var newChunks = SnapshotChunks.Split(Snapshot(sim), 80);
            Assert.Greater(oldChunks.Count, 1);

            var asm = new SnapshotAssembler();
            byte[] completed = null;
            for (int i = 0; i < newChunks.Count; i++)
            {
                completed = asm.Add(newChunks[i], snapshotSeq: 20, out bool acc);
                Assert.IsTrue(acc);
            }
            Assert.IsNotNull(completed);

            // Delayed chunk from older sequence on the same tick must report accepted == false.
            Assert.IsNull(asm.Add(oldChunks[0], snapshotSeq: 19, out bool staleAccepted));
            Assert.IsFalse(staleAccepted, "Stale same-tick chunk must not be treated as accepted");
        }

        [Test]
        public void RemoteInterpolation_FirstPausedSnapshot_HydratesRemoteWorldImmediately()
        {
            var server = new Simulation();
            server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            server.Spawn(1, new Vector2(300f, 0f), 1000f, 300f, Loadouts.Proto);
            server.Step();
            server.Paused = true;

            var client = new ClientPrediction();
            Assert.IsTrue(client.OnSnapshot(Snapshot(server), ackSeq: 0, ownUnitId: -1, now: 1.0));
            // Without calling Remote.Advance (paused match / spectator), Remote.World must already have all units.
            Assert.AreEqual(2, client.Remote.World.Units.Count);
        }

        [Test]
        public void Pause_ClearsPendingClientAndServerInputQueues_AndDeferredReconcileBatchesSnapshots()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var q = new ServerInputQueue();
            var client = new ClientPrediction();
            client.OnSnapshot(Snapshot(server), 0, u.Id, 0.0);

            var f1 = client.Tick(Order.Move(new Vector2(400f, 0f)));
            var f2 = client.Tick(Order.Cast(0, new Vector2(400f, 0f)));
            q.Enqueue(f1);
            q.Enqueue(f2);
            Assert.AreEqual(2, client.PendingCount);

            server.Step();
            server.Paused = true;
            q.ClearPendingForPause();
            Assert.IsTrue(client.OnSnapshot(Snapshot(server), q.LastApplied, u.Id, 0.05));
            Assert.AreEqual(0, client.PendingCount, "Authoritative paused snapshot must clear pending client inputs");

            // After unpausing, stale pre-pause inputs must NOT execute on server.
            server.Paused = false;
            q.ApplyTick(server, u);
            Assert.IsNull(u.MoveTarget);
            Assert.IsNull(u.Casting);

            // Under unified server timeline, IngestSnapshot applies immediately with zero pending rollback replay.
            client.SetPaused(false);
            client.Tick(Order.Move(new Vector2(200f, 0f)));
            server.Step();
            Assert.IsTrue(client.IngestSnapshot(Snapshot(server), q.LastApplied, u.Id, 0.1));
            server.Step();
            Assert.IsTrue(client.IngestSnapshot(Snapshot(server), q.LastApplied, u.Id, 0.12));
            Assert.IsFalse(client.HasPendingReconcile);
            client.ReconcilePending();
            Assert.IsFalse(client.HasPendingReconcile);
            Assert.LessOrEqual(client.World.Tick, server.Tick);
        }

        [Test]
        public void ServerInputQueue_OverflowBurst_DoesNotCancelCastWithFollowingMoveInSameTick()
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Ikki);
            var q = new ServerInputQueue();

            // Queue > MaxQueued frames: first is Cast(0), second is Move (which cancels casts if applied same tick).
            q.Enqueue(new InputFrame(1, Order.Cast(0, new Vector2(400f, 0f))));
            q.Enqueue(new InputFrame(2, Order.Move(new Vector2(-400f, 0f))));
            for (uint s = 3; s <= ServerInputQueue.MaxQueued + 4; s++)
                q.Enqueue(new InputFrame(s, Order.None));

            q.ApplyTick(sim, u);
            Assert.IsNotNull(u.Casting, "Overflow burst must not apply Move in the same tick as Cast and cancel it");
        }

        [Test]
        public void DanteClock_MetalBatHighSpirit_RoundTripsSnapshotAndRestoresSpirit()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation(isAuthority: true);
            var bat = server.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.MetalBat);
            Assert.IsTrue(server.AddTalentCurrency(bat, TalentTier.Red, 1));
            Assert.IsTrue(server.UnlockTalent(bat, MetalBatTalents.UnbrokenSpirit));
            var d = MetalBatD.Of(bat);
            Assert.IsNotNull(d);
            d.AddSpirit(bat, MetalBatTalents.UnbrokenSpiritMaxSpirit);
            Assert.AreEqual(MetalBatTalents.UnbrokenSpiritMaxSpirit, d.Spirit, 0.01f, "Red 1 allows Spirit up to 150");

            Assert.IsTrue(server.TryAddItem(bat, ItemId.DanteClock));
            int slot = bat.FindItemSlot(ItemId.DanteClock);
            Assert.GreaterOrEqual(slot, 0);

            server.Apply(bat, Order.UseItem(slot));
            server.Step();

            var clock = DanteClockModifier.Of(bat);
            Assert.IsNotNull(clock);
            Assert.AreEqual(MetalBatTalents.UnbrokenSpiritMaxSpirit, clock.SavedZenitsuCharge, 0.01f);

            // Must round-trip cleanly through both direct ReadState and LocalHost sync without throwing InvalidDataException.
            byte[] snap = Snapshot(server);
            var mirror = new Simulation(isAuthority: false);
            Assert.DoesNotThrow(() => Restore(mirror, snap));
            var mirroredClock = DanteClockModifier.Of(mirror.GetUnit(bat.Id));
            Assert.IsNotNull(mirroredClock);
            Assert.AreEqual(MetalBatTalents.UnbrokenSpiritMaxSpirit, mirroredClock.SavedZenitsuCharge, 0.01f);

            var hostClient = new ClientPrediction();
            Assert.DoesNotThrow(() => hostClient.SyncLocalHost(snap, snap.Length, bat.Id));
            Assert.AreEqual(server.Tick, hostClient.World.Tick);

            // Drain Spirit before clock expires (as if taking/dealing hits), then verify expiry restores full 150 Spirit.
            d.Spirit = 20f;
            for (int i = 0; i < Ticks(ItemCatalog.DanteClockDuration + 0.2) && DanteClockModifier.Of(bat) != null; i++)
            {
                d.OutOfCombatElapsed = 0f;
                server.Step();
            }
            Assert.IsNull(DanteClockModifier.Of(bat));
            Assert.AreEqual(MetalBatTalents.UnbrokenSpiritMaxSpirit, d.Spirit, 0.01f);
        }

        [Test]
        public void InputPacket_WriteTo_PreservesDiscreteCastBeyondMaxFrames()
        {
            var frames = new List<InputFrame> { new InputFrame(1, Order.Cast(0, new Vector2(500f, 0f))) };
            for (uint s = 2; s <= InputPacket.MaxFrames + 10; s++)
                frames.Add(new InputFrame(s, Order.Move(new Vector2(s * 10f, 0f))));

            var bytes = InputPacket.Write(frames);
            var read = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(bytes, read));
            Assert.AreEqual(InputPacket.MaxFrames, read.Count);
            Assert.AreEqual(1u, read[0].Seq, "unacked discrete Cast must stay in the wire packet even past MaxFrames moves");
            Assert.AreEqual(OrderKind.Cast, read[0].Order.Kind);
            Assert.AreEqual((uint)(InputPacket.MaxFrames + 10), read[read.Count - 1].Seq, "newest move must also be included");
            for (int i = 1; i < read.Count; i++)
                Assert.Greater(read[i].Seq, read[i - 1].Seq, "emitted frames must stay strictly ordered by seq");
        }

        [Test]
        public void ServerInputQueue_BurstShedding_CoalescesMovesAndPreservesDiscreteCast()
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var q = new ServerInputQueue();

            uint seq = 0;
            q.Enqueue(new InputFrame(++seq, Order.Stop()));
            uint castSeq = ++seq;
            q.Enqueue(new InputFrame(castSeq, Order.Cast(0, new Vector2(600f, 0f))));
            // Push > MaxQueued * 2 non-coalescable alternating Move orders plus duplicate moves to force shedding.
            for (int i = 0; i < ServerInputQueue.MaxQueued * 3; i++)
            {
                bool forMaster = (i & 1) == 0;
                q.Enqueue(new InputFrame(++seq, Order.Move(new Vector2(i * 10f, 0f)).WithMaster(forMaster)));
                q.Enqueue(new InputFrame(++seq, Order.Move(new Vector2(i * 10f + 5f, 0f)).WithMaster(forMaster)));
            }

            q.ApplyTick(sim, u); // Applies Stop(1) and triggers CompactAndShed(MaxQueued * 2).
            Assert.AreEqual(1u, q.LastApplied, "shedding expendable moves must never advance LastApplied past queued discrete Cast");

            q.ApplyTick(sim, u); // Must execute the preserved Cast(2) next tick.
            Assert.AreEqual(castSeq, q.LastApplied);
            Assert.IsNotNull(u.Dash, "discrete Cast at head must never be dropped by burst shedding");
        }

        [Test]
        public void ClientPrediction_SameTickSetPaused_ClearsPendingAndProtectsRtt()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var client = new ClientPrediction();
            client.OnSnapshot(Snapshot(server), 0, u.Id, 0.0);

            // Establish a clean 100 ms RTT baseline.
            var f0 = client.Tick(Order.Move(new Vector2(100f, 0f)), 0.0);
            server.Step();
            client.OnSnapshot(Snapshot(server), f0.Seq, u.Id, 0.10);
            Assert.IsTrue(client.HasMeasuredRtt);
            Assert.AreEqual(100.0, client.SmoothedRttMs, 1.0);

            // Queue pre-pause orders, then pause on the same server tick.
            var f1 = client.Tick(Order.Move(new Vector2(200f, 0f)), 0.20);
            var f2 = client.Tick(Order.Cast(0, new Vector2(600f, 0f)), 0.22);
            Assert.AreEqual(2, client.PendingCount);

            client.SetPaused(true);
            Assert.AreEqual(0, client.PendingCount, "same-tick pause must clear pending orders immediately");

            // Hold pause for 5 seconds, unpause, and receive an ack of the pre-pause seq: RTT must stay at ~100 ms.
            client.SetPaused(false);
            server.Step();
            client.OnSnapshot(Snapshot(server), f2.Seq, u.Id, 5.25);
            Assert.AreEqual(100.0, client.SmoothedRttMs, 1.0, "5-second pause duration must never poison SmoothedRttMs");
        }

        [Test]
        public void ClientPrediction_ShouldSendInputPacket_ThrottlesIdleHeartbeatTo4Hz()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var client = new ClientPrediction();
            client.OnSnapshot(Snapshot(server), 0, u.Id, 0.0);
            Assert.IsFalse(client.ShouldSendInputPacket(0.0), "empty pending never transmits");

            // Idle heartbeat enqueued at t=0: transmits immediately once, then throttles to 4 Hz while awaiting ack.
            var hb = client.Tick(Order.None, 0.0);
            Assert.AreEqual(1, client.PendingCount);
            Assert.IsTrue(client.ShouldSendInputPacket(0.0), "initial heartbeat transmits immediately");

            int sendsBeforeInterval = 0;
            for (int tick = 1; tick < Ticks(ClientPrediction.HeartbeatIntervalSeconds); tick++)
            {
                double now = tick * (double)Simulation.TickDt;
                client.Tick(Order.None, now);
                if (client.ShouldSendInputPacket(now)) sendsBeforeInterval++;
            }
            Assert.AreEqual(0, sendsBeforeInterval, "idle heartbeat must not flood UDP at 60 Hz while waiting for ack");
            Assert.IsTrue(client.ShouldSendInputPacket(ClientPrediction.HeartbeatIntervalSeconds),
                "idle heartbeat retransmits once HeartbeatIntervalSeconds elapses");
            Assert.IsFalse(client.ShouldSendInputPacket(ClientPrediction.HeartbeatIntervalSeconds + Simulation.TickDt));

            // As soon as a real player order arrives, transmit resumes at 60 Hz immediately.
            client.Tick(Order.Move(new Vector2(300f, 0f)), ClientPrediction.HeartbeatIntervalSeconds + 2 * Simulation.TickDt);
            Assert.IsTrue(client.ShouldSendInputPacket(ClientPrediction.HeartbeatIntervalSeconds + 2 * Simulation.TickDt));
            Assert.IsTrue(client.ShouldSendInputPacket(ClientPrediction.HeartbeatIntervalSeconds + 3 * Simulation.TickDt));

            // Karn's algorithm: acking the retransmitted lost heartbeat must not pollute SmoothedRttMs.
            server.Step();
            client.OnSnapshot(Snapshot(server), hb.Seq, u.Id, ClientPrediction.HeartbeatIntervalSeconds + 0.10);
            Assert.IsFalse(client.HasMeasuredRtt, "retransmitted heartbeat ack must not inject retransmit delay into RTT");
        }

        [Test]
        public void ServerInputQueue_TailShedMove_AdvancesLastAppliedWhenQueueEmpties()
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var q = new ServerInputQueue();
            var client = new ClientPrediction();
            client.OnSnapshot(Snapshot(sim), 0, u.Id, 0.0);

            const int discreteCount = ServerInputQueue.MaxQueued * 2 + 1;
            for (int i = 0; i < discreteCount; i++)
                q.Enqueue(client.Tick(Order.Stop(), i * 0.001));
            var tailMove = client.Tick(Order.Move(new Vector2(500f, 0f)), 0.02);
            q.Enqueue(tailMove);
            Assert.AreEqual(discreteCount + 1, client.PendingCount);

            // First ApplyTick consumes Stop(1) and triggers CompactAndShed(MaxQueued * 2), shedding tailMove.
            q.ApplyTick(sim, u);
            Assert.AreEqual(1u, q.LastApplied, "shedding trailing Move must not advance LastApplied past queued discrete orders");

            for (int i = 1; i < discreteCount; i++)
                q.ApplyTick(sim, u);
            Assert.AreEqual(tailMove.Seq, q.LastApplied,
                "once queue drains empty, LastApplied must advance past shed tail Move so client ack clears pending");

            sim.Step();
            Assert.IsTrue(client.OnSnapshot(Snapshot(sim), q.LastApplied, u.Id, 0.1));
            Assert.AreEqual(0, client.PendingCount, "client pending list must clear cleanly to 0");
        }

        [Test]
        public void OrderReleaseCast_RoundTripsAndReleasesLiShuwenQ_NeverFiresRecastOrBuffers()
        {
            var sim = new Simulation();
            var li = sim.Spawn(0, Vector2.Zero, 2000f, 320f, Loadouts.LiShuwen);
            var target = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 320f);
            var q = LiShuwenQ.Of(li);
            Assert.IsTrue(q.SupportsHoldChargeRelease(li));

            // Wire round-trip of Order.ReleaseCast.
            var wire = InputPacket.Write(new[] { new InputFrame(7, Order.ReleaseCast(0, new Vector2(400f, 0f))) });
            var parsed = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(wire, parsed));
            Assert.AreEqual(1, parsed.Count);
            Assert.AreEqual(OrderKind.ReleaseCast, parsed[0].Order.Kind);

            // Start Q charge, advance 0.3 s, then release early via Order.ReleaseCast.
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, target.Position)));
            Assert.AreEqual(q, li.Casting);
            for (int i = 0; i < Ticks(0.3); i++) sim.Step();
            Assert.AreEqual(q, li.Casting);
            Assert.IsTrue(sim.Apply(li, parsed[0].Order));
            Assert.IsNotNull(li.Dash, "Order.ReleaseCast must launch charged LiShuwenQ early");

            // Complete dash to hit target and open Q2 recast; a late ReleaseCast must be a no-op (never fire Q2 or buffer).
            for (int i = 0; i < Ticks(0.4); i++) sim.Step();
            Assert.IsTrue(q.RecastOpen);
            Assert.IsFalse(q.Recast.SupportsHoldChargeRelease(li));
            Assert.IsFalse(sim.Apply(li, Order.ReleaseCast(0, target.Position)));
            Assert.IsTrue(q.RecastOpen, "late Order.ReleaseCast must never trigger Q2 recast");
            Assert.AreEqual(0, li.BufferedOrders.Count);
        }

        [Test]
        public void SnapshotCompression_RoundTripsSingleAndMultiChunk_AndShrinksRealMatchSnapshots()
        {
            TestData.EnsureNpcLoaded();
            var sim = new Simulation();
            string[] heroes = { Loadouts.Ikki, Loadouts.Zenitsu, Loadouts.Vespa, Loadouts.LiShuwen, Loadouts.LeiHeng, Loadouts.MetalBat };
            string[] masters = { Loadouts.Kiritsugu, Loadouts.Rin, Loadouts.Ilyasviel, Loadouts.Len, Loadouts.Shiro, Loadouts.Kiritsugu };
            for (int i = 0; i < 6; i++)
            {
                var h = sim.Spawn(i % 2, new Vector2((i - 2.5f) * 200f, (i % 2) * 300f), 2000f, 350f, heroes[i]);
                sim.SpawnMaster(h, masters[i]);
            }
            sim.Step();

            byte[] raw;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w, includeHistory: false);
                raw = ms.ToArray();
            }

            var compressor = new SnapshotCompressor();
            var chunks = new List<byte[]>();
            var pool = new List<byte[]>();
            SnapshotChunks.Split(raw, raw.Length, 1100, chunks, pool, compressor);
            int totalWireBytes = chunks.Sum(c => c.Length);
            Assert.Less(totalWireBytes, raw.Length * 0.65, $"Expected strong LZ4 compression on 3v3+Masters snapshot (raw={raw.Length}, wire={totalWireBytes})");
            Assert.LessOrEqual(chunks.Count, 2, $"3v3+Masters compressed snapshot should fit in <=2 VPN chunks (raw={raw.Length}, wire={totalWireBytes}, chunks={chunks.Count})");
            Assert.IsTrue(SnapshotChunks.TryReadTick(chunks[0], out long parsedTick) && parsedTick == sim.Tick);

            var asm = new SnapshotAssembler();
            byte[] restored = null;
            for (int i = chunks.Count - 1; i >= 0; i--)
                restored = asm.Add(chunks[i], snapshotSeq: 1);
            Assert.IsNotNull(restored);
            CollectionAssert.AreEqual(raw, restored);

            // Force multi-chunk out-of-order reassembly of a compressed snapshot.
            var smallChunks = new List<byte[]>();
            SnapshotChunks.Split(raw, raw.Length, 180, smallChunks, null, compressor);
            Assert.Greater(smallChunks.Count, 2);
            var asm2 = new SnapshotAssembler();
            byte[] restoredMulti = null;
            for (int i = smallChunks.Count - 1; i >= 0; i--)
                restoredMulti = asm2.Add(smallChunks[i], snapshotSeq: 2);
            Assert.IsNotNull(restoredMulti);
            CollectionAssert.AreEqual(raw, restoredMulti);
        }

        [Test]
        public void SnapshotCompression_RejectsMalformedBombs_AndFallsBackOnIncompressibleData()
        {
            // Random incompressible bytes must fall back to raw without expanding.
            var rng = new System.Random(12345);
            var randomState = new byte[512];
            rng.NextBytes(randomState);
            BinaryPrimitivesWriteTick(randomState, 77L);

            var compressor = new SnapshotCompressor();
            Assert.IsFalse(compressor.TryCompress(randomState, randomState.Length, out _, out _));
            var rawChunks = new List<byte[]>();
            SnapshotChunks.Split(randomState, randomState.Length, 1100, rawChunks, null, compressor);
            Assert.AreEqual(1, rawChunks.Count);
            Assert.AreEqual(0, rawChunks[0][9] & SnapshotChunks.CompressedFlag);
            var asm = new SnapshotAssembler();
            CollectionAssert.AreEqual(randomState, asm.Add(rawChunks[0]));

            // Malformed decompression bombs & corrupted streams must return false cleanly.
            byte[] bomb = new byte[16];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bomb, SnapshotCompressor.MaxUncompressedBytes + 1);
            Assert.IsFalse(SnapshotCompressor.TryDecompress(bomb, 0, bomb.Length, out _));

            byte[] zeroOffset = new byte[12];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(zeroOffset, 32);
            zeroOffset[4] = 0x10; // 1 literal, 4-byte match
            zeroOffset[5] = 0xAA;
            zeroOffset[6] = 0x00; zeroOffset[7] = 0x00; // invalid offset 0
            Assert.IsFalse(SnapshotCompressor.TryDecompress(zeroOffset, 0, 8, out _));

            // Compressed chunk whose decompressed tick mismatches header tick must be rejected.
            byte[] badChunk = new byte[SnapshotChunks.HeaderBytes + 8];
            BinaryPrimitivesWriteTick(badChunk, 99L);
            badChunk[8] = 0;
            badChunk[9] = (byte)(1 | SnapshotChunks.CompressedFlag);
            Assert.IsNull(new SnapshotAssembler().Add(badChunk, 1, out bool accepted));
            Assert.IsFalse(accepted);
        }

        [Test]
        public void ReadState_ReusesAttackClocks_DynamicProps_AndShiftedModifiers()
        {
            var server = new Simulation();
            var a = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var b = server.Spawn(1, new Vector2(400f, 0f), 1000f, 300f, Loadouts.Proto);

            // Launch a projectile, start a dash, spawn an airborne dynamic prop, and stack 3 distinct modifiers.
            server.LaunchProjectile(a, a.Abilities[0], Vector2.UnitX, 500f, 2000f, 3f, ProjectileParams.Linear(40f, 1));
            server.StartDash(a, a.Abilities[0], new Vector2(600f, 0f), 400f, DashParams.Default(60f));
            var prop = server.SpawnAirborneProp(a, MapPropKind.TrashBin, new Vector2(120f, 0f), 0.5f, 1.5f, 180f, shieldLevel: 2);
            server.ApplyModifier<StunModifier>(b, a, 0.25f);
            server.ApplyModifier<RootModifier>(b, a, 2.0f);
            server.ApplyModifier<RevokeModifier>(b, a, 2.5f);

            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(server));

            var mirrorA = mirror.GetUnit(a.Id);
            var mirrorB = mirror.GetUnit(b.Id);
            var firstProjClock = mirror.Projectiles[0].Clock;
            var firstDashClock = mirrorA.Dash.Clock;
            var firstProp = mirror.DynamicProps[0];
            var firstStun = mirrorB.Modifiers[0];
            var firstRoot = mirrorB.Modifiers[1];
            var firstRevoke = mirrorB.Modifiers[2];

            // Step until StunModifier expires so RootModifier + RevokeModifier shift indices down,
            // while projectile/dash clocks remain active and the airborne prop lands to Resting.
            for (int t = 0; t < Ticks(0.35); t++) server.Step();
            server.LandMapProp(prop.Id, new Vector2(150f, 20f), 1.1f);
            byte[] snap2 = Snapshot(server);
            Restore(mirror, snap2);

            Assert.AreSame(firstProjClock, mirror.Projectiles[0].Clock, "Projectile AttackClock must be reused across ReadState");
            Assert.AreSame(firstDashClock, mirrorA.Dash.Clock, "Dash AttackClock must be reused across ReadState");
            Assert.AreSame(firstProp, mirror.DynamicProps[0], "DynamicMapProp instance must be reused across ReadState");
            Assert.AreEqual(DynamicPropState.Resting, mirror.DynamicProps[0].State);
            Assert.AreEqual(0, mirror.DynamicProps[0].ShieldLevel, "Reused DynamicMapProp must clear airborne shield level");
            Assert.AreEqual(-1, mirror.DynamicProps[0].OwnerId, "Reused DynamicMapProp must reset OwnerId when Resting");
            Assert.AreEqual(0f, mirror.DynamicProps[0].PeakHeight, "Reused DynamicMapProp must reset PeakHeight when Resting");

            Assert.AreEqual(2, mirrorB.Modifiers.Count);
            Assert.AreSame(firstRoot, mirrorB.Modifiers[0], "Shifted trailing RootModifier must be swapped & reused without realloc");
            Assert.AreSame(firstRevoke, mirrorB.Modifiers[1], "Shifted trailing RevokeModifier must be swapped & reused without realloc");

            // Re-apply StunModifier at the tail; mirror must reuse the pooled StunModifier instance cleanly.
            server.ApplyModifier<StunModifier>(b, a, 1.0f);
            byte[] snap3 = Snapshot(server);
            Restore(mirror, snap3);

            Assert.AreEqual(3, mirrorB.Modifiers.Count);
            Assert.AreSame(firstRoot, mirrorB.Modifiers[0]);
            Assert.AreSame(firstRevoke, mirrorB.Modifiers[1]);
            Assert.AreSame(firstStun, mirrorB.Modifiers[2], "Re-applied modifier must be rented from per-unit pool without realloc");
            CollectionAssert.AreEqual(snap3, Snapshot(mirror), "Reused instances must preserve bit-exact snapshot round-trip");
        }

        [Test]
        public void SnapshotChunks_Split_CachesOscillatingLastChunkSizes_AndDecompressIntoReusesBuffer()
        {
            var payloadA = new byte[1200];
            var payloadB = new byte[1235];
            for (int i = 8; i < payloadA.Length; i++) payloadA[i] = (byte)(i & 7);
            for (int i = 8; i < payloadB.Length; i++) payloadB[i] = (byte)((i * 3) & 15);
            BinaryPrimitivesWriteTick(payloadA, 10L);
            BinaryPrimitivesWriteTick(payloadB, 11L);

            var pool = new List<byte[]>();
            var chunks = new List<byte[]>();

            SnapshotChunks.Split(payloadA, payloadA.Length, 400, chunks, pool);
            var lastChunkA = chunks[chunks.Count - 1];

            SnapshotChunks.Split(payloadB, payloadB.Length, 400, chunks, pool);
            var lastChunkB = chunks[chunks.Count - 1];
            Assert.AreNotEqual(lastChunkA.Length, lastChunkB.Length);

            // Returning to payloadA's exact last-chunk length must hit the pooled array instead of allocating.
            SnapshotChunks.Split(payloadA, payloadA.Length, 400, chunks, pool);
            Assert.AreSame(lastChunkA, chunks[chunks.Count - 1], "Oscillating last-chunk size A must hit chunkPool cache");

            SnapshotChunks.Split(payloadB, payloadB.Length, 400, chunks, pool);
            Assert.AreSame(lastChunkB, chunks[chunks.Count - 1], "Oscillating last-chunk size B must hit chunkPool cache");

            // Verify SnapshotCompressor.TryDecompressInto reuses buffer cleanly.
            var comp = new SnapshotCompressor();
            Assert.IsTrue(comp.TryCompress(payloadA, payloadA.Length, out var compressed, out int compressedLen));
            byte[] reusable = new byte[2048];
            Assert.IsTrue(SnapshotCompressor.TryDecompressInto(compressed, 0, compressedLen, ref reusable, out int outLen));
            Assert.AreEqual(payloadA.Length, outLen);
            for (int i = 0; i < payloadA.Length; i++) Assert.AreEqual(payloadA[i], reusable[i]);
        }

        sealed class TestVisionIsolationAbility : Ability
        {
            public bool Isolate;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) { }
            public override bool IsolatesEnemyVisionActive(Unit owner, out float visionCap)
            {
                visionCap = Isolate ? 450f : -1f;
                return Isolate;
            }
        }

        [Test]
        public void Simulation_CachedAbilityCapabilities_TrackDynamicAbilityAdds()
        {
            TestData.EnsureNpcLoaded();
            var sim = new Simulation();
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var b = sim.Spawn(1, new Vector2(300f, 0f), 1000f, 300f, Loadouts.Proto);

            // Plain Proto duel has none of the specialized capabilities.
            Assert.IsFalse(sim.HasInteractivePropBatter());
            Assert.IsFalse(sim.TryGetEnemyVisionIsolation(b.Team, out _));
            var p = sim.LaunchProjectile(b, b.Abilities[0], -Vector2.UnitX, 600f, 1000f, 2f, ProjectileParams.Linear(40f, 1));
            Assert.AreEqual(1f, sim.ProjectileSpeedScale(p));

            // Dynamically adding an ability that overrides IsolatesEnemyVisionActive updates the cache immediately.
            var visAb = a.AddAbility(new TestVisionIsolationAbility { Isolate = true });
            Assert.IsTrue(sim.TryGetEnemyVisionIsolation(b.Team, out float cap));
            Assert.AreEqual(450f, cap);
            visAb.Isolate = false;
            Assert.IsFalse(sim.TryGetEnemyVisionIsolation(b.Team, out _));

            // Spawning a prop-clutter hero updates HasInteractivePropBatter immediately.
            sim.Spawn(0, new Vector2(100f, 0f), 1000f, 300f, Loadouts.MetalBat);
            Assert.IsTrue(sim.HasInteractivePropBatter());
        }

        static byte[] WriteStateWithOptions(Simulation sim, bool includeHistory, bool includeDeathRecap, bool includeInterpTrailer)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                sim.WriteState(w, includeHistory, includeDeathRecap, includeInterpTrailer);
            return ms.ToArray();
        }

        [Test]
        public void LocalHostDirectAlias_ZeroReadState_ReflectsStepsPauseAndResetControl()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation();
            var hostHero = server.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var enemy = server.Spawn(1, new Vector2(400f, 0f), 2000f, 350f, Loadouts.Zenitsu);
            var client = new ClientPrediction();
            var queue = new ServerInputQueue();

            client.SyncLocalHost(server, hostHero.Id);
            Assert.IsTrue(client.IsLocalHost);
            Assert.AreSame(server, client.World, "Direct host sync must alias authoritative Simulation directly");
            Assert.AreSame(server, client.RemoteWorld);
            Assert.AreEqual(0, client.LocalReadCount);
            Assert.AreEqual(0, client.Remote.WorldReadCount);

            var frame = client.CreateLocalHostFrame(Order.Move(new Vector2(300f, 0f)));
            queue.Enqueue(frame);
            queue.ApplyTick(server, hostHero);
            server.Step();
            client.SyncLocalHost(server, hostHero.Id);

            Assert.AreEqual(server.Tick, client.World.Tick);
            Assert.Greater(client.OwnUnit.Position.X, 0f);
            Assert.AreEqual(0, client.LocalReadCount, "Direct host sync must perform zero ReadState calls");
            Assert.AreEqual(0, client.Remote.WorldReadCount);

            client.SetPaused(true, 0);
            Assert.IsTrue(server.Paused);
            Assert.AreEqual((sbyte)0, client.World.PauseTeam);
            Assert.IsTrue(client.IsServerSimulationPaused);

            client.SetPaused(false);
            Assert.IsFalse(server.Paused);
            Assert.IsFalse(client.IsServerSimulationPaused);

            uint discarded = client.ResetControl(server, enemy.Id);
            Assert.AreEqual(frame.Seq, discarded);
            Assert.IsTrue(client.IsLocalHost);
            Assert.AreSame(server, client.World);
            Assert.AreEqual(enemy.Id, client.OwnUnitId);
            Assert.AreEqual(0, client.LocalReadCount);
        }

        [Test]
        public void CompactAttackClock_AndDeadTemporarySummons_RoundTripAndShrinkSnapshots()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation();
            var ikki = server.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var enemy = server.Spawn(1, new Vector2(200f, 0f), 2000f, 350f, Loadouts.Billy);

            // Spawn both an untouched default AttackClock projectile and one slowed by IkkiD.
            var pIdle = server.LaunchProjectile(ikki, ikki.Abilities[0], Vector2.UnitX, 500f, 2000f, 3f, ProjectileParams.Linear(40f, 1));
            var pSlowed = server.LaunchProjectile(enemy, enemy.Abilities[0], -Vector2.UnitX, 500f, 2000f, 3f, ProjectileParams.Linear(40f, 1));
            pSlowed.Clock.Multiplier = 1.25f;
            server.Step();
            Assert.AreEqual(ikki.Id, pSlowed.Clock.SlowOwnerId, "IkkiD must capture and slow nearby enemy projectile");

            byte[] fullWithClocks = Snapshot(server);
            var mirrorClocks = new Simulation(isAuthority: false);
            Restore(mirrorClocks, fullWithClocks);
            CollectionAssert.AreEqual(fullWithClocks, Snapshot(mirrorClocks), "Compact AttackClock must round-trip bit-exactly (default and slowed)");
            Assert.AreEqual(pIdle.Clock.Id, mirrorClocks.Projectiles[0].Clock.Id);
            Assert.AreEqual(1.25f, mirrorClocks.Projectiles[1].Clock.Multiplier, 1e-5f);
            Assert.AreEqual(ikki.Id, mirrorClocks.Projectiles[1].Clock.SlowOwnerId);

            // Spawn 6 temporary wards/summons and kill them so dead-temporary compaction engages on network snapshots.
            Assert.IsTrue(ikki.hasAttackClockCaptor);
            Assert.IsFalse(enemy.hasAttackClockCaptor);
            var deadIds = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                var wUnit = server.Spawn(0, new Vector2(100f * i, 200f), 100f, 200f);
                wUnit.Kind = (i & 1) == 0 ? UnitKind.Ward : UnitKind.Summon;
                wUnit.OwnerUnitId = ikki.Id;
                deadIds.Add(wUnit.Id);
            }
            byte[] aliveNetSnap = WriteStateWithOptions(server, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: false);
            for (int i = 0; i < deadIds.Count; i++)
                server.GetUnit(deadIds[i]).Health = 0f;
            server.Step();

            byte[] deadNetSnap = WriteStateWithOptions(server, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: false);
            Assert.Less(deadNetSnap.Length, aliveNetSnap.Length - 180,
                $"6 dead temporary summons/wards must compact significantly (alive={aliveNetSnap.Length} B, dead={deadNetSnap.Length} B)");

            var mirrorNet = new Simulation(isAuthority: false);
            Restore(mirrorNet, deadNetSnap);
            byte[] reEncoded = WriteStateWithOptions(mirrorNet, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: false);
            CollectionAssert.AreEqual(deadNetSnap, reEncoded, "Compact dead temporary summons must round-trip bit-exactly");
            for (int i = 0; i < deadIds.Count; i++)
            {
                var mu = mirrorNet.GetUnit(deadIds[i]);
                Assert.IsFalse(mu.IsAlive);
            }
        }

        [Test]
        public void SnapshotAssembler_TryAdd_ReusesDecompressBuffer_AndSurvivesTransientSegmentOverwrite()
        {
            TestData.EnsureNpcLoaded();
            var sim = new Simulation();
            var h0 = sim.Spawn(0, new Vector2(-200f, 0f), 2000f, 350f, Loadouts.Ikki);
            var h1 = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 350f, Loadouts.Billy);
            sim.SpawnMaster(h0, Loadouts.Kiritsugu);
            sim.SpawnMaster(h1, Loadouts.Rin);

            var compressor = new SnapshotCompressor();
            var segs = new List<System.ArraySegment<byte>>(4);
            var chunkBufs = new List<byte[]>(4);
            var asm = new SnapshotAssembler();

            byte[] firstBuf0 = null;
            byte[] firstDecompBuf = null;
            for (int t = 1; t <= 5; t++)
            {
                sim.Apply(h0, Order.Move(new Vector2(-200f + t * 80f, 0f)));
                sim.Step();
                byte[] raw = WriteStateWithOptions(sim, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: true);

                // Force multi-chunk compressed reassembly with 200 B chunks.
                SnapshotChunks.SplitSegments(raw, raw.Length, 200, segs, chunkBufs, compressor);
                Assert.Greater(segs.Count, 1);
                if (firstBuf0 == null) firstBuf0 = chunkBufs[0];
                else Assert.AreSame(firstBuf0, chunkBufs[0], "SplitSegments must reuse fixed-capacity chunk buffers");

                bool done = false;
                System.ArraySegment<byte> assembled = default;
                // Deliver out of order and immediately clobber a transient copy to prove Partial copies out of FishNet Reader._buffer.
                var transient = new byte[256];
                for (int c = segs.Count - 1; c >= 0; c--)
                {
                    var seg = segs[c];
                    System.Buffer.BlockCopy(seg.Array, seg.Offset, transient, 16, seg.Count);
                    done = asm.TryAdd(new System.ArraySegment<byte>(transient, 16, seg.Count), (uint)t, out assembled, out bool accepted);
                    Assert.IsTrue(accepted);
                    for (int k = 0; k < transient.Length; k++) transient[k] = 0xEE;
                }
                Assert.IsTrue(done);
                Assert.AreEqual(raw.Length, assembled.Count);
                for (int b = 0; b < raw.Length; b++)
                    Assert.AreEqual(raw[b], assembled.Array[assembled.Offset + b]);

                if (firstDecompBuf == null) firstDecompBuf = asm.DecompressScratchBuffer;
                else Assert.AreSame(firstDecompBuf, asm.DecompressScratchBuffer, "SnapshotAssembler.TryAdd must reuse decompressScratch without realloc");
            }
        }

        [Test]
        public void RemoteClient_InterpTrailer_ReadsOncePerSnapshot_AndMatchesLegacyPath()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation();
            var u0 = server.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var u1 = server.Spawn(1, new Vector2(450f, 0f), 2000f, 350f, Loadouts.Billy);
            server.Apply(u0, Order.Move(new Vector2(600f, 200f)));
            server.Apply(u1, Order.Cast(0, u0.Position));

            var clientTrailer = new ClientPrediction();
            var clientLegacy = new ClientPrediction();

            for (int t = 1; t <= 40; t++)
            {
                if (t == 15) server.Paused = true;
                if (t == 18) server.Paused = false;
                if (!server.Paused && t != 18) server.Step();

                double now = t * (double)Simulation.TickDt;
                byte[] withTrailer = WriteStateWithOptions(server, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: true);
                byte[] withoutTrailer = WriteStateWithOptions(server, includeHistory: false, includeDeathRecap: false, includeInterpTrailer: false);

                if (t == 15 || t == 18)
                {
                    Assert.IsTrue(clientTrailer.ApplySameTickUpdate(new System.ArraySegment<byte>(withTrailer), u0.Id));
                    Assert.IsTrue(clientLegacy.ApplySameTickUpdate(withoutTrailer, u0.Id));
                }
                else if (!server.Paused)
                {
                    Assert.IsTrue(clientTrailer.OnSnapshot(new System.ArraySegment<byte>(withTrailer), 0, u0.Id, now));
                    Assert.IsTrue(clientLegacy.OnSnapshot(withoutTrailer, 0, u0.Id, now));
                }

                if (clientTrailer.ShouldAdvanceRemote) clientTrailer.Remote.Advance(now);
                if (clientLegacy.ShouldAdvanceRemote) clientLegacy.Remote.Advance(now);

                Assert.AreEqual(clientLegacy.IsServerSimulationPaused, clientTrailer.IsServerSimulationPaused);
                Assert.AreEqual(clientLegacy.ShouldAdvanceRemote, clientTrailer.ShouldAdvanceRemote);
                Assert.AreEqual(clientLegacy.World.Tick, clientTrailer.World.Tick);
                if (clientLegacy.Remote.TryGetPosition(u0.Id, out var lp0))
                {
                    Assert.IsTrue(clientTrailer.Remote.TryGetPosition(u0.Id, out var tp0));
                    Assert.AreEqual(lp0.X, tp0.X, 1e-3f);
                    Assert.AreEqual(lp0.Y, tp0.Y, 1e-3f);
                }
                if (clientLegacy.Remote.TryGetHeight(u0.Id, out float lh0))
                {
                    Assert.IsTrue(clientTrailer.Remote.TryGetHeight(u0.Id, out float th0));
                    Assert.AreEqual(lh0, th0, 1e-3f);
                }
            }

            Assert.AreEqual(0, clientTrailer.LocalReadCount, "Trailer snapshot path must never run a second ReadState into localWorld");
            Assert.Greater(clientLegacy.LocalReadCount, 20);
            Assert.AreEqual(clientLegacy.Remote.WorldReadCount, clientTrailer.Remote.WorldReadCount,
                "Both paths must load Remote.World the exact same number of times");
        }

        [Test]
        public void HeroReadStatePools_BillyQ_BillyW_IkkiT_RoundTripCleanlyAcrossRepeatedReads()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation();
            var ikki = server.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var dummy = server.Spawn(1, new Vector2(200f, 0f), 2000f, 350f, Loadouts.Proto);
            var billy = server.Spawn(1, new Vector2(600f, 0f), 2000f, 350f, Loadouts.Billy);

            // IkkiT hits nearby dummy (populating pending delayed hits) while Billy outside stun radius fires Q chain + W scatter burst.
            Assert.IsTrue(server.Apply(ikki, Order.Cast(10, dummy.Position)));
            Assert.IsTrue(server.Apply(billy, Order.Cast(0, new Vector2(300f, 0f))));
            var mirror = new Simulation(isAuthority: false);
            bool sawBillyQState = false, sawBillyWState = false, sawIkkiTState = false;

            for (int t = 0; t < Ticks(2.2); t++)
            {
                if (t == Ticks(0.35)) server.Apply(billy, Order.Cast(1, new Vector2(320f, 40f)));
                server.Step();
                if (BillyQ.Of(billy).HasSnapshotState) sawBillyQState = true;
                if (BillyW.Of(billy).HasSnapshotState) sawBillyWState = true;
                if (IkkiT.Of(ikki).HasSnapshotState) sawIkkiTState = true;
                byte[] snap = Snapshot(server);
                Restore(mirror, snap);
                CollectionAssert.AreEqual(snap, Snapshot(mirror), $"Pooled ReadState diverged at tick {server.Tick}");
            }
            Assert.IsTrue(sawBillyQState, "Test must exercise BillyQ pooled chain state");
            Assert.IsTrue(sawBillyWState, "Test must exercise BillyW pooled primary/burst state");
            Assert.IsTrue(sawIkkiTState, "Test must exercise IkkiT pooled pending-hit state");
        }

        [Test]
        public void ModifierSources_CapturedAndRoundTripCleanlyInSnapshots()
        {
            TestData.EnsureNpcLoaded();
            var server = new Simulation();
            var hei = server.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Hei);
            var target = server.Spawn(1, new Vector2(120f, 0f), 2000f, 350f, Loadouts.Ikki);

            int heiQIdx = hei.abilities.IndexOf(HeiQ.Of(hei));
            int heiEIdx = hei.abilities.IndexOf(HeiE.Of(hei));
            Assert.GreaterOrEqual(heiQIdx, 0);
            Assert.GreaterOrEqual(heiEIdx, 0);

            using (server.Acting(hei, heiQIdx))
                server.ApplyModifier<StunModifier>(target, hei, 1.5f);
            using (server.Acting(hei, heiEIdx))
                server.ApplyModifier<InvisibleModifier>(hei, hei, 2.0f);
            using (server.BeginItemDamageScope(ItemId.GuardCharm))
                server.ApplyDefense(hei, hei, 2, 2.5f, 360f, ParryKind.None, persistent: true);
            using (server.Acting(hei, heiQIdx))
            {
                var slow = server.ApplyModifier<ElectrifiedPropSlowModifier>(target, hei, 1.0f, isDirect: false);
                Assert.IsNotNull(slow);
                slow.TotalDuration = 1.0f;
                slow.SlowPercent = 50f;
            }
            using (server.Acting(hei, heiQIdx))
                server.ElectrifyMapProp(42, hei, 5.0f, 200f, 10f, 0f, shockSlowPercent: 50f, shockSlowDuration: 0.5f);

            var mirror = new Simulation(isAuthority: false);
            byte[] snap = Snapshot(server);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            var mHei = mirror.GetUnit(hei.Id);
            var mTarget = mirror.GetUnit(target.Id);

            var stun = mTarget.FindModifier<StunModifier>();
            Assert.IsNotNull(stun);
            Assert.IsTrue(stun.TryGetSource(out var stunKind, out short stunIdx));
            Assert.AreEqual(ModifierSourceKind.HeroAbility, stunKind);
            Assert.AreEqual(heiQIdx, stunIdx);

            var inv = mHei.FindModifier<InvisibleModifier>();
            Assert.IsNotNull(inv);
            Assert.IsTrue(inv.TryGetSource(out var invKind, out short invIdx));
            Assert.AreEqual(ModifierSourceKind.HeroAbility, invKind);
            Assert.AreEqual(heiEIdx, invIdx);

            var def = mHei.FindModifier<DefenseModifier>();
            Assert.IsNotNull(def);
            Assert.IsTrue(def.TryGetSource(out var defKind, out short defIdx));
            Assert.AreEqual(ModifierSourceKind.Item, defKind);
            Assert.AreEqual((short)ItemId.GuardCharm, defIdx);

            var propSlow = mTarget.FindModifier<ElectrifiedPropSlowModifier>();
            Assert.IsNotNull(propSlow);
            Assert.IsTrue(propSlow.TryGetSource(out var slowKind, out short slowIdx));
            Assert.AreEqual(ModifierSourceKind.HeroAbility, slowKind);
            Assert.AreEqual(heiQIdx, slowIdx);

            Assert.IsTrue(mirror.TryGetElectrifiedProp(42, out var mProp));
            Assert.AreEqual(heiQIdx, mProp.SourceAbilityIndex);
        }
    }
}
