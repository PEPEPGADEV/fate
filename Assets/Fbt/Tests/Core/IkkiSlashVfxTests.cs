using System;
using System.IO;
using Fbt.Vfx;
using NUnit.Framework;
using Application = UnityEngine.Application;

namespace Fbt.Core.Tests
{
    /// <summary>
    /// ikki_slash.vpcf as the game plays it (ikki_q.lua: CP0 at the caster, CP2 = (facing angle, 0, delay)).
    /// Numbers come from the effect file: lifespan 0.9, roll = CP2.x - 45, color to black by 0.3 of life,
    /// alpha = curve(age / life) falling from 1 at 0 to 0 at 1.25, spin strength 0.2 → 0 over the first second.
    /// </summary>
    public class IkkiSlashVfxTests
    {
        const float Dt = 1f / 60f;
        const string EffectFile = "Assets/Art/Vfx/Resources/vfx/particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf.txt";

        static ParticleSystem Slash(float facingDegrees, float delay = 0f)
        {
            string path = Path.Combine(Application.dataPath, "..", EffectFile);
            if (!File.Exists(path)) Assert.Ignore("Run Fbt/VFX/Import Particles first.");
            var s = new ParticleSystem(new ParticleSystemDefinition("ikki_slash", File.ReadAllText(path), null), 1);
            s.SetControlPoint(2, ControlPoint.At(new System.Numerics.Vector3(facingDegrees, 0f, delay)));
            return s;
        }

        static void Run(ParticleSystem s, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) s.Step(Dt);
        }

        [Test]
        public void OneParticle_RollIsFacingMinus45()
        {
            var s = Slash(90f);
            s.Step(Dt);
            Assert.That(s.Particles.Count, Is.EqualTo(1));
            // One step of spin at strength 0.2 moves it by under 0.1 rad.
            Assert.That(s.Particles.Floats(Field.Roll)[0], Is.EqualTo(45f * MathF.PI / 180f).Within(0.1f));
        }

        [Test]
        public void ColorBlackAtThreeTenthsOfLife_AlphaFallsByCurve_DeadAfterLifespan()
        {
            var s = Slash(0f);
            Run(s, 0.3f * 0.9f + Dt);
            Assert.That(s.Particles.Vectors(Field.Color)[0].Length(), Is.LessThan(0.01f));

            Run(s, 0.45f - 0.3f * 0.9f);
            float alphaMid = s.Particles.Floats(Field.Alpha)[0];
            Assert.That(alphaMid, Is.InRange(0.35f, 0.75f));

            Run(s, 0.4f);
            Assert.That(s.Particles.Floats(Field.Alpha)[0], Is.LessThan(alphaMid));

            Run(s, 0.1f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Assert.That(s.IsFinished, Is.True);
        }

        [Test]
        public void SpinSlowsWithOperatorStrength()
        {
            var s = Slash(0f);
            s.Step(Dt);
            float r0 = s.Particles.Floats(Field.Roll)[0];
            s.Step(Dt);
            float early = MathF.Abs(s.Particles.Floats(Field.Roll)[0] - r0);
            Run(s, 0.8f);
            float r1 = s.Particles.Floats(Field.Roll)[0];
            s.Step(Dt);
            float late = MathF.Abs(s.Particles.Floats(Field.Roll)[0] - r1);
            Assert.That(late, Is.LessThan(early * 0.5f));
        }

        [Test]
        public void StartDelayComesFromCp2Z()
        {
            var s = Slash(0f, delay: 0.1f);
            Run(s, 0.05f);
            Assert.That(s.Particles.Count, Is.EqualTo(0));
            Run(s, 0.1f);
            Assert.That(s.Particles.Count, Is.EqualTo(1));
        }
    }
}
