using System;
using System.Numerics;

namespace Fbt.Vfx
{
    // Force generators (m_ForceGenerators), ported from Source2Viewer
    // (ValveResourceFormat/Particles/ForceGenerators, MIT). C_OP_BasicMovement runs them.

    sealed class AttractToControlPoint : ForceGenerator
    {
        readonly Vector3 componentScale;
        readonly FloatInput forceAmount, minimumDistance, forceAmountMin;
        readonly bool applyMinForce;
        readonly float falloff;
        readonly TransformInput transform;

        public AttractToControlPoint(Kv kv) : base(kv)
        {
            componentScale = kv.Vec("m_vecComponentScale", Vector3.One);
            forceAmount = kv.FloatInput("m_fForceAmount", 100f);
            minimumDistance = kv.FloatInput("m_fMinimumDistance", 0f);
            forceAmountMin = kv.FloatInput("m_fForceAmountMin", 0f);
            applyMinForce = kv.Bool("m_bApplyMinForce");
            falloff = kv.Float("m_fFalloffPower", 2f);
            int cp = kv.Int("m_nControlPointNumber");
            bool scaleLocal = kv.Bool("m_bScaleLocal");
            var defTransform = (uint)cp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(cp, scaleLocal) : TransformInput.Identity;
            transform = kv.TransformInput("m_TransformInput", defTransform);
        }

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var t = transform.Next(s);
            var target = t.Translation;
            var scale = Vector3.TransformNormal(componentScale, t) * strength;
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                float amount = forceAmount.Eval(s, i);
                if (applyMinForce) amount = Math.Max(amount, forceAmountMin.Eval(s, i));
                var diff = pos[i] - target;
                float distance = diff.Length();
                if (distance < minimumDistance.Eval(s, i)) distance = 1f;
                if (distance <= PMath.FloatEpsilon) continue;
                float magnitude = amount / distance * PMath.PowQuarterSteps(distance, -falloff);
                forces[i] -= diff * magnitude * scale;
            }
        }
    }

    sealed class RandomForce : ForceGenerator
    {
        readonly Vector3 min, max;

        public RandomForce(Kv kv) : base(kv)
        {
            min = kv.Vec("m_MinForce");
            max = kv.Vec("m_MaxForce");
        }

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var low = min * strength;
            var range = max * strength - low;
            for (int i = 0; i < s.Particles.Count; i++)
                forces[i] += low + range * new Vector3(s.Random.Next01(), s.Random.Next01(), s.Random.Next01());
        }
    }

    sealed class TwistAroundAxis : ForceGenerator
    {
        readonly float forceAmount;
        readonly Vector3 axis;
        readonly bool localSpace;
        readonly int cp, axisCp;

        public TwistAroundAxis(Kv kv, int behaviorVersion) : base(kv)
        {
            forceAmount = kv.Float("m_fForceAmount");
            axis = kv.Vec("m_TwistAxis", Vector3.UnitZ);
            localSpace = kv.Bool("m_bLocalSpace");
            cp = kv.Int("m_nControlPointNumber");
            axisCp = behaviorVersion >= 3 ? cp : 0;
        }

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var a = PMath.SafeNormalize(localSpace ? Vector3.TransformNormal(axis, s.ControlPoint(axisCp).Rotation) : axis);
            var center = s.ControlPoint(cp).Position;
            float amount = forceAmount * strength;
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                var delta = pos[i] - center;
                if (delta.LengthSquared() <= PMath.FloatEpsilon) continue;
                var direction = PMath.SafeNormalize(delta);
                float alignment = 1f - Vector3.Dot(direction, a);
                if (alignment * alignment <= PMath.FloatEpsilon) continue;
                forces[i] += Vector3.Cross(direction, a) * amount;
            }
        }
    }

    sealed class CurlNoiseForce : ForceGenerator
    {
        readonly string noiseType;
        readonly VectorInput frequency, scale, offset, offsetRate;
        readonly FloatInput worleySeed, worleyJitter;

        public CurlNoiseForce(Kv kv) : base(kv)
        {
            noiseType = kv.Str("m_nNoiseType", "PARTICLE_DIR_NOISE_PERLIN");
            frequency = kv.VectorInput("m_vecNoiseFreq", new Vector3(0.02f));
            scale = kv.VectorInput("m_vecNoiseScale", new Vector3(1000f));
            offset = kv.VectorInput("m_vecOffset", Vector3.Zero);
            offsetRate = kv.VectorInput("m_vecOffsetRate", Vector3.Zero);
            worleySeed = kv.FloatInput("m_flWorleySeed", 0f);
            worleyJitter = kv.FloatInput("m_flWorleyJitter", 0.875f);
        }

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                var sample = offset.Eval(s, i) + s.Age * offsetRate.Eval(s, i) + pos[i] * frequency.Eval(s, i);
                var noise = noiseType switch
                {
                    "PARTICLE_DIR_NOISE_CURL" => Noise.Curl3D(sample),
                    "PARTICLE_DIR_NOISE_WORLEY_BASIC" => Noise.WorleyOffset3D(sample, worleyJitter.Eval(s, i), worleySeed.Eval(s, i)),
                    _ => Noise.ValueVector3(sample),
                };
                forces[i] += noise * scale.Eval(s, i) * strength;
            }
        }
    }
}
