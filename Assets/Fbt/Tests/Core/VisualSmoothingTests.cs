using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class VisualSmoothingTests
    {
        static byte[] WriteBytes(Simulation sim)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) sim.WriteState(w);
            return stream.ToArray();
        }

        // A world whose only unit stands at x after `ticks` steps toward (x, 0).
        static byte[] StateWithUnitAt(float x, float speed)
        {
            var sim = new Simulation();
            var u = sim.Spawn(0, Vector2.Zero, 1000f, speed);
            sim.IssueMove(u, new Vector2(x, 0f));
            for (int i = 0; i < 10; i++) sim.Step();
            return WriteBytes(sim);
        }

        static (Simulation world, VisualSmoothing smoothing) WalkThreeTicks()
        {
            var world = new Simulation();
            var u = world.Spawn(0, Vector2.Zero, 1000f, 300f);
            var smoothing = new VisualSmoothing();
            smoothing.OnTick(world);
            world.IssueMove(u, new Vector2(1000f, 0f));
            for (int i = 0; i < 3; i++)
            {
                world.Step();
                smoothing.OnTick(world);
            }
            return (world, smoothing);
        }

        static float X(VisualSmoothing s, float t)
        {
            Assert.IsTrue(s.TryGetPosition(0, t, out var p));
            return p.X;
        }

        [Test]
        public void BlendsBetweenTicks()
        {
            var (_, s) = WalkThreeTicks();
            Assert.AreEqual(2.5f * PerTick(300f), X(s, 0.5f), 0.01f);
            Assert.IsFalse(s.TryGetPosition(5, 0.5f, out _));
        }

        [Test]
        public void Correction_NoJump_ThenFadesOut()
        {
            var (world, s) = WalkThreeTicks();
            using (var r = new BinaryReader(new MemoryStream(StateWithUnitAt(50f, 300f)))) world.ReadState(r);

            float before = 3 * PerTick(300f);
            s.OnCorrected(world);
            Assert.AreEqual(before, X(s, 1f), 0.01f, "visual stays where it was at the correction");

            s.Decay(0.1);
            Assert.AreEqual(50f - (50f - before) * (float)System.Math.Exp(-2), X(s, 1f), 0.01f);
            s.Decay(1.0);
            Assert.AreEqual(50f, X(s, 1f), 0.01f);
        }

        [Test]
        public void LargeCorrection_Snaps()
        {
            var (world, s) = WalkThreeTicks();
            using (var r = new BinaryReader(new MemoryStream(StateWithUnitAt(1000f, 30000f)))) world.ReadState(r);

            s.OnCorrected(world);
            Assert.AreEqual(1000f, X(s, 0.3f), 0.01f);
        }

        [Test]
        public void ShortTeleport_SnapsOnTick()
        {
            var (world, s) = WalkThreeTicks();
            var u = world.Units[0];
            var target = u.Position + new Vector2(0f, 100f);
            world.Step();
            Assert.IsTrue(MasterCore.TryTeleportHero(world, u, target));
            s.OnTick(world);

            Assert.IsTrue(s.TryGetPosition(u.Id, 0.25f, out var drawn));
            Assert.AreEqual(target.X, drawn.X, 0.01f);
            Assert.AreEqual(target.Y, drawn.Y, 0.01f);
        }

        [Test]
        public void ShortTeleport_SnapsOnCorrection()
        {
            var (world, s) = WalkThreeTicks();
            var u = world.Units[0];
            var target = u.Position + new Vector2(0f, 100f);

            var server = new Simulation();
            using (var r = new BinaryReader(new MemoryStream(WriteBytes(world)))) server.ReadState(r);
            server.Step();
            Assert.IsTrue(MasterCore.TryTeleportHero(server, server.Units[0], target));

            using (var r = new BinaryReader(new MemoryStream(WriteBytes(server)))) world.ReadState(r);
            s.OnCorrected(world);

            Assert.IsTrue(s.TryGetPosition(u.Id, 0.25f, out var drawn));
            Assert.AreEqual(target.X, drawn.X, 0.01f);
            Assert.AreEqual(target.Y, drawn.Y, 0.01f);
        }
    }
}
