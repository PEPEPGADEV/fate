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
            Assert.IsTrue(interp.TryGetPosition(0, out _), "own unit is interpolated on the unified timeline");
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
                if (drawn == null || interp.RenderTick < interp.World.Tick) continue;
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
            Assert.That(DelaySeconds(interp), Is.InRange(0.055, 0.13), "covers the 60 ms of jitter");
            foreach (var s in speeds) Assert.That(s, Is.InRange(260f, 340f));
        }

        [Test]
        public void SingleLagSpike_DoesNotPinDelayHigh()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.IssueMove(u, new Vector2(100000f, 0f));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= Ticks(2); t++)
            {
                server.Step();
                // Inject one 120 ms outlier packet in the middle of a clean 60 Hz stream.
                double spike = t == 60 ? 0.12 : 0.0;
                double now = t * (double)Simulation.TickDt + spike;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            Assert.That(DelaySeconds(interp), Is.LessThan(0.05),
                "trimmed-percentile jitter window must ignore a single 120 ms lag spike");
        }

        [Test]
        public void Unpause_CrossingBufferedPausedSnapshot_NeverReFreezesWorld()
        {
            var server = new Simulation();
            server.Spawn(0, Vector2.Zero, 1000f, 300f);
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 4; t++)
            {
                server.Step();
                if (t == 3) server.Paused = true;
                else server.Paused = false;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.SetLivePaused(server.Paused);
                interp.Record(mirror, ownUnitId: 0, t * (double)Simulation.TickDt, bytes);
            }
            // Live state is unpaused; advancing across buffered paused tick 3 must keep World.Paused == false.
            interp.SetLivePaused(false);
            for (int t = 5; t <= 12; t++)
            {
                interp.Advance(t * (double)Simulation.TickDt);
                Assert.IsFalse(interp.World.Paused, "crossing a buffered paused snapshot must never re-freeze World");
            }
        }

        [Test]
        public void ProjectileInterpolation_MatchesRenderTickPhase()
        {
            var server = new Simulation();
            var caster = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            var proj = server.LaunchProjectile(caster, null, Vector2.UnitX, 600f, 3000f, 5f, ProjectileParams.Linear(40f, 1));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 20; t++)
            {
                server.Step();
                double now = t * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            Assert.IsTrue(interp.TryGetProjectilePosition(proj.Id, out var drawnPos));
            double expectedX = interp.RenderTick * PerTick(600f);
            Assert.AreEqual(expectedX, drawnPos.X, 1.0, "projectile interpolation must be in exact phase with RenderTick");
        }

        [Test]
        public void ClientFreeze_BurstWakeupSnapshots_DoesNotPinDelayHigh()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.IssueMove(u, new Vector2(100000f, 0f));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 60; t++)
            {
                server.Step();
                double now = t * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            // Simulate a 0.6 s alt-tab / OS freeze delivering 36 queued snapshots on the exact same wake-up frame.
            double wakeNow = 60 * (double)Simulation.TickDt + 0.6;
            for (int t = 61; t <= 96; t++)
            {
                server.Step();
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, wakeNow, bytes);
            }
            interp.Advance(wakeNow);

            for (int i = 1; i <= 10; i++)
            {
                server.Step();
                double now = wakeNow + i * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            Assert.That(DelaySeconds(interp), Is.LessThan(0.05),
                "0.6 s freeze wake-up burst at the same timestamp must collapse and never pin DelayTicks high");
        }

        [Test]
        public void SustainedLatencyStepUp_ReanchorsWindowAndRecoversQuickly()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.IssueMove(u, new Vector2(100000f, 0f));
            var arrivals = new Queue<(double at, byte[] state)>();

            int totalTicks = Ticks(2.5);
            for (int t = 1; t <= totalTicks; t++)
            {
                server.Step();
                // Clean link for the first 1.0 s, then a permanent +200 ms one-way latency jump.
                double extraLatency = t > 60 ? 0.20 : 0.0;
                arrivals.Enqueue((t * (double)Simulation.TickDt + extraLatency, Snapshot(server)));
            }

            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();
            double lastStarveNow = -1.0;
            for (int frame = 1; frame <= totalTicks; frame++)
            {
                double now = frame * (double)Simulation.TickDt;
                while (arrivals.Count > 0 && arrivals.Peek().at <= now + 1e-9)
                {
                    var bytes = arrivals.Dequeue().state;
                    using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                    interp.Record(mirror, ownUnitId: 0, now, bytes);
                }
                interp.Advance(now);
                if (now > 1.0 && interp.IsStarving) lastStarveNow = now;
            }

            Assert.IsFalse(interp.IsStarving, "interpolator must not stay starved after latency step-up");
            Assert.That(lastStarveNow, Is.LessThanOrEqualTo(1.35),
                "sustained +200 ms latency shift must re-anchor and stop starving within ~0.35 s (not 1.4 s)");
        }

        [Test]
        public void UnderflowBoost_RaisesDelayImmediately_EvenWithExistingJitter()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.IssueMove(u, new Vector2(100000f, 0f));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            // Feed 40 ticks with steady ~2.4-tick (40 ms) jitter so lastJitterTicks >> 0.5 ticks.
            double lastNow = 0.0;
            for (int t = 1; t <= 40; t++)
            {
                server.Step();
                double jitter = (t % 4 == 0) ? 0.040 : 0.0;
                double now = System.Math.Max(lastNow + 0.001, t * (double)Simulation.TickDt + jitter);
                lastNow = now;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            double delayBefore = interp.DelayTicks;
            Assert.Greater(delayBefore, RemoteInterpolation.MinDelayTicks + 1.5, "baseline jitter must already exceed 0.5 ticks");

            // Starve the stream so RenderTick overtakes latestTick and triggers underflowBoost.
            bool starved = false;
            for (int i = 1; i <= 15; i++)
            {
                lastNow += Simulation.TickDt;
                interp.Advance(lastNow);
                if (interp.IsStarving) { starved = true; break; }
            }

            Assert.IsTrue(starved, "stopping snapshots must trigger underflow");
            Assert.Greater(interp.DelayTicks, delayBefore + 0.25,
                "first underflow must raise DelayTicks immediately on top of existing measured jitter");
        }

        [Test]
        public void ClientFrameHitch_250ms_DoesNotFalselyStarve()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.IssueMove(u, new Vector2(100000f, 0f));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 60; t++)
            {
                server.Step();
                double now = t * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            // Simulate a 250 ms client render hitch: 15 server ticks arrive together at now = 1.25 before Advance.
            double hitchNow = 60 * (double)Simulation.TickDt + 0.25;
            for (int t = 61; t <= 75; t++)
            {
                server.Step();
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, hitchNow, bytes);
            }
            interp.Advance(hitchNow);

            Assert.IsFalse(interp.IsStarving, "250 ms client frame hitch must not overshoot latestTick and falsely starve");
            Assert.That(DelaySeconds(interp), Is.LessThan(0.05),
                "collapsed hitch burst must not inflate DelayTicks");
        }

        [Test]
        public void ClientFreeze_RealisticStopwatchBurst_DoesNotPinDelayHigh()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.IssueMove(u, new Vector2(100000f, 0f));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 60; t++)
            {
                server.Step();
                double now = t * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            // Simulate a 0.6 s OS freeze delivering 36 wake-up snapshots 100 µs apart (real Stopwatch.GetTimestamp()).
            double wakeNow = 60 * (double)Simulation.TickDt + 0.6;
            for (int i = 0; i < 36; i++)
            {
                server.Step();
                double now = wakeNow + i * 0.0001;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
            }
            interp.Advance(wakeNow + 36 * 0.0001);

            double lastNow = wakeNow + 36 * 0.0001;
            for (int i = 1; i <= 30; i++)
            {
                server.Step();
                lastNow = wakeNow + i * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, lastNow, bytes);
                interp.Advance(lastNow);
            }
            Assert.That(DelaySeconds(interp), Is.LessThan(0.06),
                "0.6 s freeze wake-up burst with 100 µs Stopwatch steps must collapse and keep delay low");

            // Simulate a 150 ms client render hitch delivering 9 queued snapshots 100 µs apart on the recovery frame.
            double hitchNow = lastNow + 0.15;
            for (int i = 0; i < 9; i++)
            {
                server.Step();
                double now = hitchNow + i * 0.0001;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
            }
            interp.Advance(hitchNow + 9 * 0.0001);

            for (int i = 1; i <= 10; i++)
            {
                server.Step();
                double now = hitchNow + i * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            Assert.That(DelaySeconds(interp), Is.LessThan(0.06),
                "150 ms client hitch burst with 100 µs Stopwatch steps must collapse and keep delay low");
        }

        [Test]
        public void PrunesLoadedStatesImmediately_AndPoolsStaleProjectileLists()
        {
            var server = new Simulation();
            var caster = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.LaunchProjectile(caster, null, Vector2.UnitX, 500f, 200f, 0.25f, ProjectileParams.Linear(32f, 1));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 120; t++)
            {
                server.Step();
                double now = t * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                // Mix rawState == null (pooled internal serialization) and rawState != null paths.
                interp.Record(mirror, ownUnitId: 0, now, (t & 1) == 0 ? bytes : null);
                interp.Advance(now);
            }

            Assert.LessOrEqual(interp.BufferedStateCount, 6,
                "Snapshots strictly older than worldTick must be pruned immediately after LoadState (never lingering to HistoryLength)");
            Assert.GreaterOrEqual(interp.PooledProjectileListCount, 1,
                "Expired projectile sample lists must be returned to projectileListPool for reuse");

            // Launching a fresh projectile after cleanup must reuse the pooled list.
            int pooledBefore = interp.PooledProjectileListCount;
            server.LaunchProjectile(caster, null, Vector2.UnitY, 500f, 600f, 1.0f, ProjectileParams.Linear(32f, 1));
            server.Step();
            double nextNow = 121 * (double)Simulation.TickDt;
            var nextBytes = Snapshot(server);
            using (var r = new BinaryReader(new MemoryStream(nextBytes))) mirror.ReadState(r);
            interp.Record(mirror, ownUnitId: 0, nextNow, nextBytes);
            Assert.AreEqual(pooledBefore - 1, interp.PooledProjectileListCount,
                "New projectile ID must rent from projectileListPool instead of allocating");
        }

        [Test]
        public void RecordWithRawState_PoolsAndReusesStateBuffers()
        {
            var server = new Simulation();
            var u = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.IssueMove(u, new Vector2(5000f, 0f));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 40; t++)
            {
                server.Step();
                double now = t * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            Assert.GreaterOrEqual(interp.PooledStateBufferCount, 1,
                "Passing rawState bytes must copy into pooled buffers and return them when pruned instead of bypassing stateBufferBuckets");
        }

        [Test]
        public void GameSnapshotRate_JitteryLink_NeverStalls()
        {
            var (speeds, interp) = Run(maxJitter: 0.04, ticksPerSnapshot: SnapshotChunks.TicksPerSnapshot);
            Assert.That(DelaySeconds(interp), Is.InRange(0.05, 0.13), "covers 30 Hz interval plus 40 ms jitter");
            foreach (var s in speeds) Assert.That(s, Is.InRange(260f, 340f));
        }

        [Test]
        public void PruneStaleProjectileHistories_WorksOnOddTickParity30Hz()
        {
            var server = new Simulation();
            var caster = server.Spawn(0, Vector2.Zero, 1000f, 300f);
            server.LaunchProjectile(caster, null, Vector2.UnitX, 600f, 300f, 0.25f, ProjectileParams.Linear(32f, 1));
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            for (int t = 1; t <= 160; t++)
            {
                server.Step();
                // Odd-tick-only 30 Hz snapshots (t = 1, 3, 5, ...): (tick & 15) is never 0.
                if ((t & 1) == 0) continue;
                double now = t * (double)Simulation.TickDt;
                var bytes = Snapshot(server);
                using (var r = new BinaryReader(new MemoryStream(bytes))) mirror.ReadState(r);
                interp.Record(mirror, ownUnitId: 0, now, bytes);
                interp.Advance(now);
            }

            Assert.GreaterOrEqual(interp.PooledProjectileListCount, 1,
                "Expired projectile histories must be pruned on odd-parity 30 Hz snapshot streams");
        }

        [Test]
        public void Advance_CorruptBufferedSnapshot_DropsEntryOnceAndRecoversOnNextValidSnapshot()
        {
            var server = new Simulation();
            var hero = server.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Proto);
            var mirror = new Simulation(isAuthority: false);
            var interp = new RemoteInterpolation();

            // Tick 1: valid baseline snapshot.
            server.Step();
            var snap1 = Snapshot(server);
            using (var r = new BinaryReader(new MemoryStream(snap1))) mirror.ReadState(r);
            interp.Record(mirror, ownUnitId: hero.Id, now: 0.0, rawState: snap1);
            interp.Advance(1.0);
            Assert.AreEqual(server.Tick, interp.World.Tick);

            // Tick 3: corrupt payload stored under valid tick header -> must fail once and be dropped.
            server.Step();
            server.Step();
            var snap3Good = Snapshot(server);
            using (var r = new BinaryReader(new MemoryStream(snap3Good))) mirror.ReadState(r);
            var snap3Bad = new byte[12];
            System.Buffer.BlockCopy(snap3Good, 0, snap3Bad, 0, 8); // keep valid tick header, truncate body
            interp.Record(mirror, ownUnitId: hero.Id, now: 2.0 * Simulation.TickDt, rawState: snap3Bad);

            Assert.Throws<InvalidDataException>(() => interp.Advance(2.0),
                "First Advance hitting a corrupt buffered snapshot must report InvalidDataException");
            Assert.DoesNotThrow(() => interp.Advance(2.0 + Simulation.TickDt),
                "Corrupt buffered snapshot must be evicted so subsequent frames do not spam exceptions forever");

            // Tick 5: next valid snapshot must recover World cleanly.
            server.Step();
            server.Step();
            var snap5 = Snapshot(server);
            using (var r = new BinaryReader(new MemoryStream(snap5))) mirror.ReadState(r);
            interp.Record(mirror, ownUnitId: hero.Id, now: 4.0 * Simulation.TickDt, rawState: snap5);
            Assert.DoesNotThrow(() => interp.Advance(3.0));
            Assert.AreEqual(server.Tick, interp.World.Tick, "RemoteInterpolation must recover on the next valid snapshot");
        }
    }
}
