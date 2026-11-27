// Created by ChatGPT/Codex.
using System;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class ThunderDanceParticleTests
    {
        static ParticleSystem Make(string body) => new ParticleSystem(new ParticleSystemDefinition("test", "{ " + body + " }", null), 42);
        static Function Fn(string body) => Functions.Create(new Kv(Core.Kv3.Parse("{ " + body + " }")).Str("_class"), new Kv(Core.Kv3.Parse("{ " + body + " }")), 12);

        [TestCase(false, 20f)]
        [TestCase(true, 0f)]
        public void SpeedRemap_UsesCurrentDeltaAndOptionalVelocityChange(bool acceleration, float expected)
        {
            var s = Make("m_nInitialParticles = 1");
            var op = (PreEmissionOperator)Fn("_class = \"C_OP_RemapSpeedtoCP\" m_nOutControlPointNumber = 2 m_nField = 1 m_flInputMax = 100 m_flOutputMax = 20 m_bUseDeltaV = " + (acceleration ? "true" : "false"));
            s.Step(0.1f); s.SetControlPointPosition(0, Vector3.UnitX * 10f); op.Operate(s, 0.1f);
            Assert.AreEqual(20f, s.ControlPoint(2).Position.Y, 0.001f);
            s.Step(0.1f); s.SetControlPointPosition(0, Vector3.UnitX * 20f); op.Operate(s, 0.1f);
            Assert.AreEqual(expected, s.ControlPoint(2).Position.Y, 0.001f);
        }

        [Test]
        public void ScalarRemap_UsesInitialScaleAndCreationWindow_IgnoresStrength()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantRadius = 10
                m_Operators = [ { _class = ""C_OP_RemapCPtoScalar"" m_nCPInput = 1 m_flInputMax = 10
                    m_flOutputMax = 2 m_nSetMethod = ""PARTICLE_SET_SCALE_INITIAL_VALUE"" m_flOpStrength = 0.1 } ]");
            s.SetControlPointPosition(1, Vector3.UnitX * 5f); s.Step(0.1f);
            Assert.AreEqual(10f, s.Particles.Floats(Field.Radius)[0], 0.001f);
            s.SetControlPointPosition(1, Vector3.UnitX * 10f); s.Step(0.1f);
            Assert.AreEqual(20f, s.Particles.Floats(Field.Radius)[0], 0.001f);
            var decay = (Operator)Fn("_class = \"C_OP_RadiusDecay\" m_flMinRadius = 20"); decay.Operate(s, 0.1f);
            Assert.IsTrue(s.Particles.HasKills);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MaintainEmitter_RefillsDeaths_AndOnlyFinalStopMayTopUp(bool final)
        {
            var s = Make("m_flConstantLifespan = 10 m_Emitters = [ { _class = \"C_OP_MaintainEmitter\" m_nParticlesToMaintain = 3 m_bFinalEmitOnStop = " + (final ? "true" : "false") + " } ]");
            s.Step(0.1f); Assert.AreEqual(3, s.Particles.Count);
            s.Particles.Kill(0); s.Particles.PruneKilled(); s.Step(0.1f); Assert.AreEqual(3, s.Particles.Count);
            s.Particles.Kill(0); s.Particles.PruneKilled(); s.EndCap(); s.Step(0.1f);
            Assert.AreEqual(final ? 3 : 2, s.Particles.Count);
            s.Particles.Clear(); s.Step(0.1f); Assert.AreEqual(0, s.Particles.Count);
            Assert.IsTrue(s.IsFinished);
        }

        [Test]
        public void MaintainEmitter_AccumulatesRateAndSpreadsCreationTimes()
        {
            var s = Make(@"m_flConstantLifespan = 10 m_Emitters = [ { _class = ""C_OP_MaintainEmitter""
                m_nParticlesToMaintain = 10 m_flEmissionRate = 5 m_bEmitInstantaneously = false } ]");
            s.Step(0.1f); Assert.AreEqual(0, s.Particles.Count);
            s.Step(0.1f); Assert.AreEqual(1, s.Particles.Count);
            Assert.AreEqual(0.1f, s.Particles.Floats(Field.CreationTime)[0], 0.001f);
        }

        [Test]
        public void PerChildControlPoint_AssignsDistinctParticlesToMatchingGroup()
        {
            var child0 = new ParticleSystemDefinition("a", "{m_nGroupID = 2}", null);
            var child1 = new ParticleSystemDefinition("b", "{m_nGroupID = 9}", null);
            var def = new ParticleSystemDefinition("root", @"{ m_nInitialParticles = 3 m_Children = [
                { m_ChildRef = ""a"" } { m_ChildRef = ""b"" } { m_ChildRef = ""a"" } ] }", p => p == "a" ? child0 : child1);
            var s = new ParticleSystem(def, 42); s.Step(0.1f);
            s.Particles.Vectors(Field.Position)[0] = Vector3.UnitX * 10f;
            s.Particles.Vectors(Field.Position)[1] = Vector3.UnitX * 20f;
            var op = (Operator)Fn("_class = \"C_OP_SetPerChildControlPoint\" m_nChildGroupID = 2 m_nFirstControlPoint = 2 m_bNumBasedOnParticleCount = true m_bSetOrientation = true");
            op.Operate(s, 1f);
            Assert.AreEqual(10f, s.Children[0].ControlPoint(2).Position.X);
            Assert.AreEqual(0f, s.Children[1].ControlPoint(2).Position.X);
            Assert.AreEqual(20f, s.Children[2].ControlPoint(2).Position.X);
            Assert.AreEqual(Vector3.UnitX, s.Children[2].ControlPoint(2).Forward);
        }

        [Test]
        public void PeriodicRestart_ReemitsSelectedChildren_KeepsOldParticlesAndClock()
        {
            var child = new ParticleSystemDefinition("a", @"{ m_flConstantLifespan = 10 m_Emitters = [
                { _class = ""C_OP_InstantaneousEmitter"" m_nParticlesToEmit = 1 } ] }", null);
            var root = new ParticleSystemDefinition("root", @"{ m_nInitialParticles = 1 m_flConstantLifespan = 10
                m_Operators = [ { _class = ""C_OP_RestartAfterDuration"" m_flDurationMin = 0.2 m_flDurationMax = 0.2 m_bOnlyChildren = true } ]
                m_Children = [ { m_ChildRef = ""a"" } ] }", p => child);
            var s = new ParticleSystem(root, 42);
            s.Step(0.1f); s.Step(0.1f); s.Step(0.1f);
            Assert.AreEqual(2, s.Children[0].Particles.Count);
            Assert.AreEqual(0.3f, s.Children[0].Age, 0.001f);
            Assert.AreEqual(0.2f, s.Children[0].Particles.Floats(Field.CreationTime)[1], 0.001f);
            s.EndCap(); s.Step(0.1f); s.Step(0.1f); s.Step(0.1f);
            Assert.AreEqual(2, s.Children[0].Particles.Count);
        }

        [Test]
        public void PinParticle_TransformsLocalOffset_ExtrapolatesAndPermanentlyReleasesOnAge()
        {
            var s = Make(@"m_nInitialParticles = 2 m_flConstantLifespan = 10 m_Operators = [
                { _class = ""C_OP_PinParticleToCP"" m_vecOffset = [10,0,0] m_flInterpolation = 2
                  m_nPinBreakType = ""PARTICLE_PIN_COLLECTION_AGE"" m_flAge = 0.15 } ]");
            s.SetControlPointOrientation(0, Vector3.UnitY, -Vector3.UnitX, Vector3.UnitZ);
            s.SetControlPointPosition(0, Vector3.UnitX * 5f); s.Step(0.1f);
            Assert.AreEqual(new Vector3(10f, 20f, 0f), s.Particles.Vectors(Field.Position)[0]);
            Assert.AreEqual(s.Particles.Vectors(Field.Position)[0], s.Particles.Vectors(Field.PositionPrevious)[0]);
            Assert.AreEqual(0f, s.Particles.Floats(Field.ForceScale)[0]);
            s.Step(0.1f); Assert.AreEqual(1f, s.Particles.Floats(Field.ForceScale)[0]);
            var at = s.Particles.Vectors(Field.Position)[0]; s.SetControlPointPosition(0, Vector3.One * 100f); s.Step(0.1f);
            Assert.AreEqual(at, s.Particles.Vectors(Field.Position)[0]);
        }

        [Test]
        public void PinLast_ReleasesPreviousIdAndKeepsItsInitialVelocity()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantLifespan = 10"); s.Step(0.1f);
            s.Particles.InitialVectors(Field.PositionPrevious)[0] = -Vector3.UnitX;
            var op = (Operator)Fn("_class = \"C_OP_PinParticleToCP\" m_nParticleSelection = \"PARTICLE_SELECTION_LAST\" m_bRetainInitialVelocity = true");
            op.Operate(s, 1f); s.AddParticle(s.Age); s.Particles.Floats(Field.ParticleId)[1] = 99;
            op.Operate(s, 1f);
            Assert.AreEqual(1f, s.Particles.Floats(Field.ForceScale)[0]);
            Assert.Less(s.Particles.Vectors(Field.PositionPrevious)[0].X, 0f);
            Assert.AreEqual(0f, s.Particles.Floats(Field.ForceScale)[1]);
        }

        [Test]
        public void Orientation_UsesSourceQAngleAndKeepsRandomRotationThroughRestart()
        {
            var s = Make(@"m_PreEmissionOperators = [ { _class = ""C_OP_SetControlPointOrientation"" m_bUseWorldLocation = true
                m_vecRotation = [0,90,0] m_vecRotationB = [0,120,0] m_bRandomize = true m_bSetOnce = true } ]");
            s.Step(0.1f); var before = s.ControlPoint(1).Forward;
            Assert.Greater(before.Y, 0.8f); Assert.LessOrEqual(before.X, 0.001f);
            s.Restart(); s.Step(0.1f);
            Assert.AreEqual(before, s.ControlPoint(1).Forward);
        }
    }
}
