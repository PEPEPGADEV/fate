using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class RemoteInterpolationTests
    {
        const double Fps = 144;

        static byte[] Snapshot(Simulation sim)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) sim.WriteState(w);
            return stream.ToArray();
        }

        // Unit 1 walks at 300 units per second on the server. The snapshot of tick t arrives at
        // t * TickDt + jitter (0..maxJitter seconds), in order, and is seen on the next rendered frame.
        // Returns the per-frame render speed (units per second) after warm-up, and the interpolator.
        static (List<float> speeds, RemoteInterpolation interp) Run(double maxJitter, int seed = 7, int ticksPerSnapshot = 1)
        {
            var server = new Simulation();
            server.Spawn(0, Vector2.Zero, 1000f, 300f);
            var other = server.Spawn(1, Vector2.Zero, 1000f, 300f);
            server.IssueMove(other, new Vector2(100000f, 0f));

            var rng = new System.Random(seed);
            var arrivals = new Queue<(double at, byte[] state)>();
            double lastArrival = 0;
            int ticks = Ticks(6);
            for (int t = 1; t <= ticks; t++)
            {
                server.Step();
                if (t % ticksPerSnapshot != 0) continue;
                lastArrival = System.Math.Max(lastArrival, t * (double)Simulation.TickDt + rng.NextDouble() * maxJitter);
                arrivals.Enqueue((lastArrival, Snapshot(server)));
            }

            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();
            var speeds = new List<float>();
            float previous = float.NaN;
            int frames = (int)(5.5 * Fps);
            for (int frame = 1; frame <= frames; frame++)
            {
                double now = frame / Fps;
                while (arrivals.Count > 0 && arrivals.Peek().at <= now)
                {
                    using (var r = new BinaryReader(new MemoryStream(arrivals.Dequeue().state))) mirror.ReadState(r);
                    interp.Record(mirror, ownUnitId: 0, now);
                }
                interp.Advance(now);
                if (!interp.TryGetPosition(1, out var p)) continue;
                if (now > 2.0 && !float.IsNaN(previous)) speeds.Add((float)((p.X - previous) * Fps));
                previous = p.X;
            }
            Assert.IsFalse(interp.TryGetPosition(0, out _), "own unit is not interpolated");
            return (speeds, interp);
        }

        static double DelaySeconds(RemoteInterpolation interp) => interp.DelayTicks * Simulation.TickDt;

        [Test]
        public void CleanLink_SmallDelay_SteadyMotion()
        {
            var (speeds, interp) = Run(maxJitter: 0);
            // Only frame quantization (1/144 s) of arrival: about one tick plus margin.
            Assert.That(DelaySeconds(interp), Is.LessThan(0.05), "under 50 ms on a clean link");
            // The render clock may drift up to 10% while it settles.
            foreach (var s in speeds) Assert.That(s, Is.InRange(260f, 340f));
        }

        // The game's snapshot rate: a sample only every TicksPerSnapshot ticks, still drawn without stalls.
        [Test]
        public void GameSnapshotRate_SteadyMotion()
        {
            var (speeds, interp) = Run(maxJitter: 0, ticksPerSnapshot: SnapshotChunks.TicksPerSnapshot);
            Assert.That(interp.DelayTicks, Is.GreaterThanOrEqualTo(SnapshotChunks.TicksPerSnapshot));
            Assert.That(DelaySeconds(interp), Is.LessThan(0.06), "one snapshot interval plus margin");
            foreach (var s in speeds) Assert.That(s, Is.InRange(260f, 340f));
        }

        // The view draws other units whole from World: it must be the server state of the tick being drawn,
        // so a cast event shows when the drawn unit reaches it, not a round trip early.
        [Test]
        public void World_IsServerStateAtRenderTick()
        {
            var server = new Simulation();
            server.Spawn(0, Vector2.Zero, 1000f, 300f);
            var other = server.Spawn(1, new Vector2(0f, 500f), 1000f, 300f, Loadouts.Proto);
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();
            var positions = new Dictionary<long, Vector2>();
            long castTick = -1;
            int checkedTicks = 0;

            for (int t = 1; t <= Ticks(2); t++)
            {
                if (t == Ticks(1))
                {
                    server.IssueCast(other, other.Abilities[0], CastTarget.At(new Vector2(600f, 500f)));
                    castTick = server.Tick;
                }
                server.Step();
                positions[server.Tick] = other.Position;
                double now = t * (double)Simulation.TickDt;
                using (var r = new BinaryReader(new MemoryStream(Snapshot(server)))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now);
                interp.Advance(now);

                var drawn = interp.World.GetUnit(1);
                if (drawn == null) continue;
                checkedTicks++;
                Assert.That(interp.World.Tick, Is.LessThanOrEqualTo(interp.RenderTick));
                Assert.That(interp.World.Tick, Is.LessThan(server.Tick), "drawn in the past, not at the newest snapshot");
                Assert.AreEqual(positions[interp.World.Tick], drawn.Position);
                Assert.That(drawn.LastCastTick, Is.LessThanOrEqualTo(interp.World.Tick), "no event from after the drawn tick");
            }
            Assert.That(checkedTicks, Is.GreaterThan(Ticks(1.5f)));
            Assert.That(interp.World.GetUnit(1).LastCastTick, Is.GreaterThan(castTick - 1), "the cast reached the drawn timeline");
        }

        [Test]
        public void JitteryLink_DelayGrows_StillNeverStalls()
        {
            var (speeds, interp) = Run(maxJitter: 0.06);
            Assert.That(DelaySeconds(interp), Is.InRange(0.06, 0.12), "covers the 60 ms of jitter");
            foreach (var s in speeds) Assert.That(s, Is.InRange(260f, 340f));
        }
    }
}
