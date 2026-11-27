// Created by ChatGPT/Codex.
using System;
using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuComboParticleTests
    {
        static ParticleSystem Make(string body) => new ParticleSystem(new ParticleSystemDefinition("combo", "{ " + body + " }", null), 42);

        [Test]
        public void LegacyDistance_RemapsCP0ToCP1_AndScalesTheInitialRadius()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantRadius = 2
                m_Operators = [ { _class = ""C_OP_DistanceBetweenCPs"" m_flInputMax = 100 m_flOutputMin = 0.1 m_flOutputMax = 2
                    m_nSetMethod = ""PARTICLE_SET_SCALE_INITIAL_VALUE"" m_flOpStrength = 0.5 } ]");
            s.SetControlPointPosition(1, Vector3.UnitX * 50f); s.Step(0.1f);
            Assert.AreEqual(2.05f, s.Particles.Floats(Field.Radius)[0], 0.001f);
            s.SetControlPointPosition(1, Vector3.UnitX * 100f); s.Step(0.1f);
            Assert.AreEqual(3.025f, s.Particles.Floats(Field.Radius)[0], 0.001f);
        }

        [Test]
        public void LegacyPercentage_UsesTheExplicitControlPointPair()
        {
            var s = Make(@"m_nInitialParticles = 1 m_flConstantRadius = 2
                m_Operators = [ { _class = ""C_OP_PercentageBetweenCPs"" m_nStartCP = 2 m_nEndCP = 3 m_flOutputMin = 2
                    m_nSetMethod = ""PARTICLE_SET_SCALE_INITIAL_VALUE"" } ]");
            s.SetControlPointPosition(2, Vector3.UnitX * -25f);
            s.SetControlPointPosition(3, Vector3.UnitX * 75f); s.Step(0.1f);
            Assert.AreEqual(3.5f, s.Particles.Floats(Field.Radius)[0], 0.001f);
        }

        [Test]
        public void LegacyPositionLock_FollowsItsAuthoredControlPoint()
        {
            var s = Make(@"m_nInitialParticles = 1 m_Operators = [ { _class = ""C_OP_PositionLock"" m_nControlPointNumber = 2 } ]");
            s.SetControlPointPosition(2, Vector3.Zero); s.Step(0.1f);
            s.SetControlPointPosition(2, Vector3.UnitY * 10f); s.Step(0.1f);
            Assert.AreEqual(10f, s.Particles.Vectors(Field.Position)[0].Y, 0.001f);
        }

        [TestCase(false, 10f, 0f)]
        [TestCase(true, 0f, 10f)]
        public void LegacyVelocityNoise_RespectsLocalOrientation(bool local, float x, float y)
        {
            var s = Make("m_nInitialParticles = 1 m_Initializers = [ { _class = \"C_INIT_InitialVelocityNoise\" m_vecOutputMin = [10,0,0] "
                + "m_vecOutputMax = [10,0,0] m_bIgnoreDt = true m_bLocalSpace = " + (local ? "true" : "false") + " } ]");
            var cp = ControlPoint.At(Vector3.Zero); cp.Forward = Vector3.UnitY; cp.Left = -Vector3.UnitX;
            s.SetControlPoint(0, cp); s.Step(0.1f);
            var velocity = s.Particles.Vectors(Field.Position)[0] - s.Particles.Vectors(Field.PositionPrevious)[0];
            Assert.AreEqual(x, velocity.X, 0.001f); Assert.AreEqual(y, velocity.Y, 0.001f);
        }
    }
}
