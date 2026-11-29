// Created by ChatGPT/Codex.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class IkkiPassiveTests
    {
        Simulation sim;
        Unit ikki, enemy;
        IkkiD Passive => IkkiD.Of(ikki);

        [OneTimeSetUp]
        public void LoadData()
        {
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/heroes/ikki/ikki.kv.txt"));
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/heroes/ikki/ikki_abilities.kv.txt"));
        }

        [SetUp]
        public void SetUp()
        {
            sim = new Simulation();
            ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f);
        }

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        Projectile Marker(Unit source, float speed = 600f, Vector2? direction = null, bool immune = false) =>
            sim.LaunchProjectile(source, null, direction ?? Vector2.UnitX, speed, 3000f, 20f, immune);
        DashState Dash(Unit source, float duration = 10f)
        {
            var p = DashParams.Default(1f); p.Level = 0; p.NoUnitHits = true; p.Duration = duration;
            sim.StartDash(source, null, source.Position + Vector2.UnitX * 3000f, 600f, p);
            return source.Dash;
        }
        static byte[] Snapshot(Simulation world)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) world.WriteState(w);
            return stream.ToArray();
        }

        [Test]
        public void D_IsPassive_WithDataNumbers_AndCannotInterruptBookW()
        {
            Assert.AreEqual(750f, Passive.Radius); Assert.AreEqual(85f, Passive.SlowPercent);
            Assert.AreEqual(1f, Passive.SlowDuration); Assert.AreEqual(15f, Passive.Cooldown);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var dash = ikki.Dash;
            Assert.IsFalse(sim.Apply(ikki, Order.Cast(9, Vector2.Zero)));
            Assert.AreSame(dash, ikki.Dash); Assert.AreEqual(-1, Passive.LastProcTick);
        }

        [Test]
        public void BornInside_SlowsDashClock_WithoutSlowingOtherActions()
        {
            var dash = Dash(enemy);
            var projectile = Marker(enemy);
            Assert.AreEqual(0, dash.Clock.SlowOwnerId);
            Assert.AreEqual(-1, projectile.Clock.SlowOwnerId);
            Assert.AreEqual(15f, Passive.CooldownRemaining);
            Assert.AreEqual(-1, ikki.LastExecuteTick);
            Run(0.5);
            Assert.That(enemy.Position.X, Is.EqualTo(645f).Within(0.01f));
            Assert.That(dash.Elapsed, Is.EqualTo(0.075f).Within(0.001f));
            Assert.That(projectile.Traveled, Is.EqualTo(300f).Within(0.01f));
            Assert.That(Passive.CooldownRemaining, Is.EqualTo(14.5f).Within(0.001f));
            Assert.AreEqual(1f, enemy.TimeScale);
        }

        [Test]
        public void ProjectileMovementAndLifetimeSlowTogether_KeepingRange()
        {
            var p = Marker(enemy);
            sim.IssueMove(enemy, new Vector2(600f, 300f));
            Run(1);
            Assert.That(p.Traveled, Is.EqualTo(90f).Within(0.01f));
            Assert.That(p.Elapsed, Is.EqualTo(0.15f).Within(0.001f));
            Assert.That(enemy.Position.Y, Is.EqualTo(300f).Within(0.01f));
            Assert.That(p.Clock.Scale, Is.EqualTo(1f));
            Run(0.5);
            Assert.That(p.Traveled, Is.EqualTo(390f).Within(0.02f));
            Assert.AreEqual(3000f, p.Distance);
        }

        [Test]
        public void EnteringRadiusLater_IsCaughtAfterMovement()
        {
            enemy = sim.Spawn(1, new Vector2(800f, 0f), 2000f, 300f);
            var p = Marker(enemy, direction: -Vector2.UnitX);
            Run(0.05);
            Assert.AreEqual(-1, p.Clock.SlowOwnerId);
            Run(0.05);
            Assert.AreEqual(ikki.Id, p.Clock.SlowOwnerId);
            Assert.That(p.Traveled, Is.LessThan(60f));
        }

        [Test]
        public void InclusiveBoundary_AlliesAndImmuneAttacksDoNotConsumeD()
        {
            var ally = sim.Spawn(0, Vector2.Zero, 2000f, 300f);
            Assert.AreEqual(-1, Marker(ally).Clock.SlowOwnerId);
            Assert.AreEqual(-1, Marker(enemy, immune: true).Clock.SlowOwnerId);
            var atEdge = sim.Spawn(1, new Vector2(750f, 0f), 2000f, 300f);
            Assert.AreEqual(ikki.Id, Marker(atEdge).Clock.SlowOwnerId);
        }

        [Test]
        public void WtfStillCapturesOnlyOneAttack_AndEndReleasesItImmediately()
        {
            sim.Wtf = true;
            var first = Marker(enemy); var second = Marker(enemy);
            Assert.AreEqual(-1, second.Clock.SlowOwnerId);
            sim.DestroyProjectile(first);
            var dash = Dash(enemy);
            Assert.AreEqual(ikki.Id, dash.Clock.SlowOwnerId);
            Assert.AreEqual(0f, Passive.CooldownRemaining);
        }

        [Test]
        public void WatchedAttacksUseCreationOrderAcrossDashesAndProjectiles()
        {
            Passive.Cooldown = 0.1f;
            var first = Marker(enemy, 0f);
            var older = Marker(enemy, 0f);
            var newer = Dash(enemy);
            sim.DestroyProjectile(first);
            Run(0.1);
            Assert.AreEqual(ikki.Id, older.Clock.SlowOwnerId);
            Assert.AreEqual(-1, newer.Clock.SlowOwnerId);
        }

        [Test]
        public void OnePassiveNeverRecapturesSameAttack_AfterItsCooldownEnds()
        {
            var p = Marker(enemy, 0f);
            Run(15);
            Assert.IsTrue(Passive.IsReady);
            Assert.AreEqual(-1, p.Clock.SlowOwnerId);
            Assert.AreEqual(ikki.Id, Marker(enemy).Clock.SlowOwnerId);
        }

        [Test]
        public void DifferentPassivesCannotStackOnSameAttack()
        {
            var secondIkki = sim.Spawn(0, new Vector2(0f, 100f), 2000f, 300f, Loadouts.Ikki);
            var p = Marker(enemy);
            Assert.AreEqual(ikki.Id, p.Clock.SlowOwnerId);
            Assert.IsTrue(IkkiD.Of(secondIkki).IsReady);
            Assert.AreEqual(secondIkki.Id, Marker(enemy).Clock.SlowOwnerId);
        }

        [Test]
        public void TimerUsesIkkisClock_PreservesOtherAttackMultipliers_EvenAfterDeath()
        {
            ikki.TimeScale = 2f;
            var p = Marker(enemy);
            p.Clock.Multiplier = 0.5f;
            sim.ApplyDamage(enemy, ikki, 2000f);
            Run(0.5);
            Assert.That(p.Traveled, Is.EqualTo(22.5f).Within(0.01f));
            Assert.AreEqual(0.5f, p.Clock.Scale);
            Assert.That(Passive.CooldownRemaining, Is.EqualTo(14f).Within(0.001f));
            Assert.AreEqual(-1, Marker(enemy).Clock.SlowOwnerId);
        }

        [Test]
        public void StunDoesNotDisablePassive_AndEndingDashReleasesCapture()
        {
            sim.Wtf = true;
            sim.ApplyModifier<StunModifier>(ikki, enemy, 2f);
            var dash = Dash(enemy, 0.03f);
            Run(0.25);
            Assert.IsNull(enemy.Dash);
            Assert.AreEqual(ikki.Id, Marker(enemy).Clock.SlowOwnerId);
        }

        [Test]
        public void SnapshotAndMirrorKeepAttackClocks_ProcAndCaptureHistory()
        {
            Dash(enemy);
            Marker(enemy);
            Run(0.25);
            var mirror = new Simulation(false);
            var bytes = Snapshot(sim);
            mirror.ReadState(new BinaryReader(new MemoryStream(bytes)));
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            for (int i = 0; i < Ticks(1.25); i++) { sim.Step(); mirror.Step(); }
            CollectionAssert.AreEqual(Snapshot(sim), Snapshot(mirror));
            Assert.AreEqual(Passive.LastProcTick, IkkiD.Of(mirror.GetUnit(0)).LastProcTick);
        }

        [TestCase(5, 0x7fc00000)] // NaN multiplier.
        [TestCase(9, 4096)] // Missing Ikki owner.
        [TestCase(21, -1)] // Negative capture count.
        [TestCase(25, 4096)] // Missing past capture owner.
        public void SnapshotRejectsMalformedAttackClock(int fieldOffset, int bits)
        {
            Marker(enemy);
            var bytes = Snapshot(sim);
            // The final projectile ends with its 29-byte captured clock and two speed-profile floats.
            int clockOffset = bytes.Length - 29 - 8;
            Array.Copy(BitConverter.GetBytes(bits), 0, bytes, clockOffset + fieldOffset, 4);
            Assert.Throws<InvalidDataException>(() => new Simulation(false).ReadState(new BinaryReader(new MemoryStream(bytes))));
        }

        [Test]
        public void PassiveProcReconcilesOverDelayedSnapshots()
        {
            var link = new SyncTests.Link(Ticks(0.1), loadout: Loadouts.Ikki, remoteAt: new Vector2(600f, 0f),
                remoteSetup: (world, remote) => world.Apply(remote, Order.Cast(2, Vector2.UnitX * 2000f)));
            for (int i = 0; i < Ticks(2); i++) link.Tick(default);
            Assert.GreaterOrEqual(IkkiD.Of(link.ServerUnit).LastProcTick, 0);
            Assert.AreEqual(IkkiD.Of(link.ServerUnit).LastProcTick, IkkiD.Of(link.Client.World.GetUnit(0)).LastProcTick);
            Assert.That(link.Client.World.GetUnit(0).Abilities[9].CooldownRemaining,
                Is.EqualTo(link.ServerUnit.Abilities[9].CooldownRemaining).Within(0.15f));
        }

        const string VfxRoot = "Assets/Art/Vfx/Resources/vfx/particles/main/heroes/ikki/ikki_d_passive/";
        [Test]
        public void GroundPlacementPreservesVelocity_AndSupportsNormalAndRadiusOffset()
        {
            var s = new Fbt.Vfx.ParticleSystem(new ParticleSystemDefinition("ground", @"{
                m_flConstantLifespan = 10 m_flConstantRadius = 3
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_MovementPlaceOnGround"" m_flOffset = 2 m_bScaleOffset = true m_bSetNormal = true } ] }", null), 1);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 200f, 20f)));
            s.Step(Simulation.TickDt);
            Assert.AreEqual(6f, s.Particles.Vectors(Field.Position)[0].Z);
            Assert.AreEqual(Vector3.UnitZ, s.Particles.Vectors(Field.Normal)[0]);
            s.Particles.Vectors(Field.PositionPrevious)[0] = s.Particles.Vectors(Field.Position)[0] - new Vector3(3f, 4f, 0f);
            s.Step(Simulation.TickDt);
            Assert.AreEqual(new Vector3(3f, 4f, 0f), s.Particles.Vectors(Field.Position)[0] - s.Particles.Vectors(Field.PositionPrevious)[0]);
        }

        [TestCase("PARTICLE_TRACE_MISS_BEHAVIOR_NONE", false)]
        [TestCase("PARTICLE_TRACE_MISS_BEHAVIOR_KILL", true)]
        public void GroundTraceMissCanLeaveParticlesOrKillThem(string behavior, bool killed)
        {
            var text = "{ m_flConstantLifespan = 10 m_Emitters = [ { _class = \"C_OP_InstantaneousEmitter\" m_nParticlesToEmit = 1 } ] "
                + "m_Initializers = [ { _class = \"C_INIT_CreateWithinSphereTransform\" } ] "
                + "m_Operators = [ { _class = \"C_OP_MovementPlaceOnGround\" m_flMaxTraceLength = 1 m_nTraceMissBehavior = \"" + behavior + "\" } { _class = \"C_OP_Decay\" } ] }";
            var s = new Fbt.Vfx.ParticleSystem(new ParticleSystemDefinition("miss", text, null), 1);
            s.SetControlPoint(0, ControlPoint.At(new Vector3(0f, 0f, 1000f)));
            s.Step(Simulation.TickDt);
            Assert.AreEqual(killed ? 0 : 1, s.Particles.Count);
            if (!killed) Assert.AreEqual(1000f, s.Particles.Vectors(Field.Position)[0].Z);
        }

        [Test]
        public void SetToCPTransformsLocalOffset_AndClearsPreviousPosition()
        {
            var s = new Fbt.Vfx.ParticleSystem(new ParticleSystemDefinition("cp", @"{
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Operators = [ { _class = ""C_OP_SetToCP"" m_nControlPointNumber = 2 m_vecOffset = [ 2, 3, 4 ] m_bOffsetLocal = true } ] }", null), 1);
            var cp = ControlPoint.At(new Vector3(100f, 200f, 300f));
            cp.Forward = Vector3.UnitY; cp.Left = -Vector3.UnitX;
            s.SetControlPoint(2, cp);
            s.Step(Simulation.TickDt);
            Assert.AreEqual(new Vector3(97f, 202f, 304f), s.Particles.Vectors(Field.Position)[0]);
            Assert.AreEqual(s.Particles.Vectors(Field.Position)[0], s.Particles.Vectors(Field.PositionPrevious)[0]);
        }

        static Fbt.Vfx.ParticleSystem Ring(string name)
        {
            var def = new ParticleSystemDefinition(name, File.ReadAllText(VfxRoot + name + ".vpcf.txt"), null);
            Assert.IsEmpty(def.Unsupported);
            return new Fbt.Vfx.ParticleSystem(def, 1);
        }

        [Test]
        public void PersistentRingUsesRadiusCP_FollowsGround_AndSurvivesUntilEndcap()
        {
            var ring = Ring("ikki_ring_always");
            ring.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 200f, 50f)));
            ring.SetControlPoint(1, ControlPoint.At(new Vector3(750f, 0f, 0f)));
            for (int i = 0; i < Ticks(2); i++) ring.Step(Simulation.TickDt);
            Assert.AreEqual(15, ring.Particles.Count);
            Assert.That(ring.Particles.Floats(Field.Radius)[0], Is.EqualTo(750f));
            Assert.That(ring.Particles.Vectors(Field.Position)[0], Is.EqualTo(new Vector3(100f, 200f, 16f)));
            ring.SetControlPoint(0, ControlPoint.At(new Vector3(400f, 500f, 10f)));
            ring.Step(Simulation.TickDt);
            Assert.That(ring.Particles.Vectors(Field.Position)[0], Is.EqualTo(new Vector3(400f, 500f, 16f)));
            ring.EndCap();
            for (int i = 0; i < Ticks(1.1); i++) ring.Step(Simulation.TickDt);
            Assert.IsTrue(ring.IsFinished);
        }

        [Test]
        public void MovementPlaceOnGround_UsesGroundHeight_AndSlopeNormal()
        {
            // Real Ikki passive ring on elevated Fuyuki road / bridge heightfield.
            var ring = Ring("ikki_ring_always");
            ring.SetGroundHeight((x, _) => x < 200f ? 256f : 384f);
            ring.SetControlPoint(0, ControlPoint.At(new Vector3(100f, 0f, 256f)));
            ring.SetControlPoint(1, ControlPoint.At(new Vector3(750f, 0f, 0f)));
            ring.Step(Simulation.TickDt);
            Assert.That(ring.Particles.Vectors(Field.Position)[0].Z, Is.EqualTo(272f).Within(0.05f));

            ring.SetControlPoint(0, ControlPoint.At(new Vector3(300f, 0f, 384f)));
            ring.Step(Simulation.TickDt);
            Assert.That(ring.Particles.Vectors(Field.Position)[0].Z, Is.EqualTo(400f).Within(0.05f));

            // Slope normal when m_bSetNormal is enabled.
            var slope = new Fbt.Vfx.ParticleSystem(new ParticleSystemDefinition("slope", @"{
                m_flConstantLifespan = 5
                m_Emitters = [ { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ]
                m_Initializers = [ { _class = ""C_INIT_CreateWithinSphereTransform"" } ]
                m_Operators = [ { _class = ""C_OP_MovementPlaceOnGround"" m_bSetNormal = true } ] }", null), 1);
            slope.SetGroundHeight((x, _) => 128f + 0.5f * x);
            slope.SetControlPoint(0, ControlPoint.At(new Vector3(0f, 0f, 148f)));
            slope.Step(Simulation.TickDt);
            Assert.That(slope.Particles.Vectors(Field.Position)[0].Z, Is.EqualTo(128f).Within(0.05f));
            var expectedNormal = Vector3.Normalize(new Vector3(-0.5f, 0f, 1f));
            Assert.That(Vector3.Distance(slope.Particles.Vectors(Field.Normal)[0], expectedNormal), Is.LessThan(0.002f));
        }

        [Test]
        public void ProcRingExpandsAndFades_WithAllTexturesPresent()
        {
            var ring = Ring("ikki_ring");
            ring.Step(Simulation.TickDt);
            Assert.Greater(ring.Particles.Count, 0);
            float radius = ring.Particles.Floats(Field.Radius)[0];
            for (int i = 0; i < Ticks(0.3); i++) ring.Step(Simulation.TickDt);
            Assert.Greater(ring.Particles.Floats(Field.Radius)[0], radius);
            foreach (var renderer in ring.Definition.Renderers.OfType<SpriteCard>())
                foreach (var texture in renderer.Layers)
                    Assert.IsTrue(File.Exists("Assets/Art/Vfx/Resources/vfx/" + texture.Texture.Replace(".vtex", ".png")));
            for (int i = 0; i < Ticks(1); i++) ring.Step(Simulation.TickDt);
            Assert.IsTrue(ring.IsFinished);
        }
    }
}
