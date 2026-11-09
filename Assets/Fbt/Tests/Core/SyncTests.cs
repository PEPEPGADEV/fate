using System.Collections.Generic;
using System.IO;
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
            server.Apply(b, Order.Move(new Vector2(300f, 500f)));
            server.ApplyModifier<StunModifier>(b, a, 2f);
            b.TimeScale = 0.5f;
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
            bytes[12] = 0xFF; // high byte of the unit count after the 8-byte tick and the WTF flag: negative
            Assert.Throws<InvalidDataException>(() => Restore(new Simulation(false), bytes));
        }

        // Simulates one client and the server with a fixed one-way delay, tick by tick.
        // The server also has a remote unit (another player) driven directly in the test.
        internal sealed class Link
        {
            public readonly Simulation Server = new Simulation();
            public readonly ServerInputQueue Queue = new ServerInputQueue();
            public readonly ClientPrediction Client = new ClientPrediction();
            public readonly Unit ServerUnit;
            public readonly Unit ServerRemote;
            readonly int delay;
            readonly Queue<(int at, InputFrame frame)> toServer = new Queue<(int, InputFrame)>();
            readonly Queue<(int at, byte[] state, uint ack)> toClient = new Queue<(int, byte[], uint)>();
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
                Client.OnSnapshot(Snapshot(Server), 0, ServerUnit.Id);
            }

            // Largest jump caused by applying a snapshot: 0 means prediction was exact.
            public float MaxCorrection { get; private set; }
            public float MaxRemoteCorrection { get; private set; }
            public Unit ClientRemote => Client.World.GetUnit(ServerRemote.Id);

            public void Tick(Order order)
            {
                now++;
                while (toClient.Count > 0 && toClient.Peek().at <= now)
                {
                    var (_, state, ack) = toClient.Dequeue();
                    var before = Client.OwnUnit.Position;
                    var remoteBefore = ClientRemote.Position;
                    Client.OnSnapshot(state, ack, ServerUnit.Id);
                    // Until a snapshot acks the first input (2 x delay ticks), each one moves the client timeline
                    // a tick ahead: the server stepped while no input had arrived yet. That is a time shift that
                    // settles the client one trip ahead of the server, not a misprediction, so it is not counted.
                    if (now <= 2 * delay + 1) continue;
                    MaxCorrection = System.Math.Max(MaxCorrection, Vector2.Distance(before, Client.OwnUnit.Position));
                    MaxRemoteCorrection = System.Math.Max(MaxRemoteCorrection, Vector2.Distance(remoteBefore, ClientRemote.Position));
                }
                toServer.Enqueue((now + delay, Client.Tick(order)));
                clientRemote[Client.World.Tick] = ClientRemote.Position;

                while (toServer.Count > 0 && toServer.Peek().at <= now) Queue.Enqueue(toServer.Dequeue().frame);
                Queue.ApplyTick(Server, ServerUnit);
                Server.Step();
                serverRemote[Server.Tick] = ServerRemote.Position;
                toClient.Enqueue((now + delay, Snapshot(Server), Queue.LastApplied));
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
            Assert.AreEqual(PerTick(300f), link.Client.OwnUnit.Position.X, 0.01f, "own unit moves on the same tick");
            Assert.AreEqual(0f, link.ServerUnit.Position.X, "server has not seen the input yet");

            link.Idle(10);
            link.Tick(Order.Cast(0, new Vector2(3000f, 0f)));
            link.Idle(Ticks(1));

            Assert.Less(link.MaxCorrection, 0.01f, "prediction never needed a correction");
            Assert.AreEqual(link.ServerUnit.Position.X, link.Client.OwnUnit.Position.X, 0.01f);
            Assert.AreEqual(11 * PerTick(300f) + 600f, link.ServerUnit.Position.X, 0.01f, "walked 11 ticks, then dash capped at range 600");
            Assert.AreEqual(10, link.Client.PendingCount, "one round trip (2 x 5 ticks) of frames stays pending");
        }

        [Test]
        public void Prediction_RemoteUnitOnClientTimeline_ExactWhileOrdersUnchanged()
        {
            // Remote dashes, then walks on with no new orders: the client knows both from the start.
            var link = new Link(delayTicks: 5, (sim, remote) =>
                sim.IssueCast(remote, remote.Abilities[0], CastTarget.At(new Vector2(2000f, 500f))));
            link.Idle(Ticks(1));

            // The client is ahead of the server by the one-way delay, yet for every tick both agree.
            Assert.AreEqual(link.Server.Tick + 5, link.ClientTick);
            Assert.Less(link.MaxRemoteCorrection, 0.01f);
            Assert.Less(link.RemoteTimelineError(0), 0.01f, "remote unit predicted exactly while its orders hold");
        }

        [Test]
        public void Prediction_RemoteOrderChange_CorrectionBoundedByRoundTrip()
        {
            var link = new Link(delayTicks: 5, (sim, remote) => sim.IssueMove(remote, new Vector2(2000f, 500f)));
            link.Idle(20);
            Assert.AreEqual(0f, link.MaxRemoteCorrection, "no corrections before the turn");
            link.Server.IssueMove(link.ServerRemote, new Vector2(-2000f, 500f));
            link.Idle(40);

            // The client learns the turn one round trip (+1 tick) late; walking back doubles the gap.
            Assert.Greater(link.MaxRemoteCorrection, 0f);
            Assert.LessOrEqual(link.MaxRemoteCorrection, 2f * PerTick(300f) * (2 * 5 + 1) + 0.01f);
            Assert.Less(link.RemoteTimelineError(link.ClientTick - 10), 0.01f, "exact again after the correction");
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

            // MaxQueued + 5 frames: 5 over the cap are applied at once, plus the tick's own frame.
            for (uint s = 2; s <= ServerInputQueue.MaxQueued + 6; s++) q.Enqueue(new InputFrame(s, Order.None));
            q.ApplyTick(sim, u);
            Assert.AreEqual(7u, q.LastApplied, "backlog cut to the cap in one tick");
        }
    }
}
