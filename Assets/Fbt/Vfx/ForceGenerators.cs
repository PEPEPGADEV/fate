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
        readonly float falloff, truncatedNegFalloff;
        readonly TransformInput transform;

        public AttractToControlPoint(Kv kv) : base(kv)
        {
            componentScale = kv.Vec("m_vecComponentScale", Vector3.One);
            forceAmount = kv.FloatInput("m_fForceAmount", 100f);
            minimumDistance = kv.FloatInput("m_fMinimumDistance", 0f);
            forceAmountMin = kv.FloatInput("m_fForceAmountMin", 0f);
            applyMinForce = kv.Bool("m_bApplyMinForce");
            falloff = kv.Float("m_fFalloffPower", 2f);
            truncatedNegFalloff = PMath.TruncateToQuarterSteps(-falloff);
            int cp = kv.Int("m_nControlPointNumber");
            bool scaleLocal = kv.Bool("m_bScaleLocal");
            var defTransform = (uint)cp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(cp, scaleLocal) : TransformInput.Identity;
            transform = kv.TransformInput("m_TransformInput", defTransform);
        }

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var t = transform.Next(s);
            var target = t.Translation;
            var pos = s.Particles.Vectors(Field.Position);
            // Scale force components along the CP's local axes: R * (S * (R^T * diff)) so uniform scale is rotation-invariant.
            bool rotateScale = componentScale.X != componentScale.Y || componentScale.Y != componentScale.Z;
            Matrix4x4 invRot = default;
            if (rotateScale)
            {
                var rot = t;
                rot.Translation = Vector3.Zero;
                invRot = Matrix4x4.Transpose(rot);
            }
            bool amountPerParticle = forceAmount.IsPerParticle;
            bool minForcePerParticle = applyMinForce && forceAmountMin.IsPerParticle;
            bool minDistPerParticle = minimumDistance.IsPerParticle;
            float constAmount = amountPerParticle ? 0f : forceAmount.Eval(s);
            float constMinForce = applyMinForce && !minForcePerParticle ? forceAmountMin.Eval(s) : 0f;
            if (applyMinForce && !amountPerParticle && !minForcePerParticle) constAmount = Math.Max(constAmount, constMinForce);
            float constMinDist = minDistPerParticle ? 0f : minimumDistance.Eval(s);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                float amount = amountPerParticle ? forceAmount.Eval(s, i) : constAmount;
                if (applyMinForce && (amountPerParticle || minForcePerParticle))
                    amount = Math.Max(amount, minForcePerParticle ? forceAmountMin.Eval(s, i) : constMinForce);
                var diff = pos[i] - target;
                float distance = diff.Length();
                float minDist = minDistPerParticle ? minimumDistance.Eval(s, i) : constMinDist;
                if (distance < minDist) distance = 1f;
                if (distance <= PMath.FloatEpsilon) continue;
                float invDist = 1f / distance;
                float decay = falloff == 2f ? invDist * invDist : falloff == 1f ? invDist : falloff == 0f ? 1f : MathF.Pow(distance, truncatedNegFalloff);
                float magnitude = amount * invDist * decay * strength;
                var scaled = rotateScale
                    ? Vector3.TransformNormal(Vector3.TransformNormal(diff, invRot) * componentScale, t)
                    : diff * componentScale;
                forces[i] -= scaled * magnitude;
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
            var a = PMath.SafeNormalize(localSpace ? Vector3.TransformNormal(axis, s.ControlPointRef(axisCp).Rotation) : axis);
            var center = s.ControlPointRef(cp).Position;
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
        enum NoiseType : byte { Perlin, Curl, WorleyBasic }
        readonly NoiseType noiseType;
        readonly VectorInput frequency, scale, offset, offsetRate;
        readonly FloatInput worleySeed, worleyJitter;

        public CurlNoiseForce(Kv kv) : base(kv)
        {
            noiseType = kv.Str("m_nNoiseType", "PARTICLE_DIR_NOISE_PERLIN") switch
            {
                "PARTICLE_DIR_NOISE_CURL" => NoiseType.Curl,
                "PARTICLE_DIR_NOISE_WORLEY_BASIC" => NoiseType.WorleyBasic,
                _ => NoiseType.Perlin,
            };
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
            int count = s.Particles.Count;
            float age = s.Age;
            bool offPer = offset.IsPerParticle, ratePer = offsetRate.IsPerParticle;
            bool freqPer = frequency.IsPerParticle, scalePer = scale.IsPerParticle;
            bool jitterPer = noiseType == NoiseType.WorleyBasic && worleyJitter.IsPerParticle;
            bool seedPer = noiseType == NoiseType.WorleyBasic && worleySeed.IsPerParticle;
            var constOff = offPer ? Vector3.Zero : offset.Eval(s);
            var constRate = ratePer ? Vector3.Zero : offsetRate.Eval(s);
            var constBase = !offPer && !ratePer ? constOff + age * constRate : Vector3.Zero;
            bool bothOffConst = !offPer && !ratePer;
            var constFreq = freqPer ? Vector3.Zero : frequency.Eval(s);
            var constScaledStrength = scalePer ? Vector3.Zero : scale.Eval(s) * strength;
            float constJitter = noiseType == NoiseType.WorleyBasic && !jitterPer ? worleyJitter.Eval(s) : 0f;
            float constSeed = noiseType == NoiseType.WorleyBasic && !seedPer ? worleySeed.Eval(s) : 0f;
            for (int i = 0; i < count; i++)
            {
                var baseOff = bothOffConst ? constBase : (offPer ? offset.Eval(s, i) : constOff) + age * (ratePer ? offsetRate.Eval(s, i) : constRate);
                var sample = baseOff + pos[i] * (freqPer ? frequency.Eval(s, i) : constFreq);
                var noise = noiseType switch
                {
                    NoiseType.Curl => Noise.Curl3D(sample),
                    NoiseType.WorleyBasic => Noise.WorleyOffset3D(sample, jitterPer ? worleyJitter.Eval(s, i) : constJitter, seedPer ? worleySeed.Eval(s, i) : constSeed),
                    _ => Noise.ValueVector3(sample),
                };
                forces[i] += scalePer ? noise * scale.Eval(s, i) * strength : noise * constScaledStrength;
            }
        }
    }

    sealed class ParentVortices : ForceGenerator
    {
        readonly float forceScale;
        readonly Vector3 twistAxis;
        readonly bool flipBasedOnYaw;

        public ParentVortices(Kv kv) : base(kv)
        {
            forceScale = kv.Float("m_flForceScale");
            twistAxis = kv.Vec("m_vecTwistAxis", Vector3.UnitZ);
            flipBasedOnYaw = kv.Bool("m_bFlipBasedOnYaw");
        }

        internal override bool ReadsParentParticles => true;

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var parent = s.Parent;
            if (parent == null || parent.Particles.Count == 0) return;
            var axis = PMath.SafeNormalize(twistAxis);
            var pos = s.Particles.Vectors(Field.Position);
            int count = s.Particles.Count;
            var pb = parent.Particles;
            var pPos = pb.Vectors(Field.Position);
            var pYaw = pb.Floats(Field.Yaw);
            var pRad = pb.Floats(Field.Radius);
            var pAlpha = pb.Floats(Field.Alpha);
            for (int v = 0; v < pb.Count; v++)
            {
                var center = flipBasedOnYaw && pYaw[v] >= MathF.PI ? -pPos[v] : pPos[v];
                float invRad = 1f / (pRad[v] + 1e-5f);
                float invRadSq = invRad * invRad;
                float vortexStrength = strength * forceScale * pAlpha[v];
                for (int i = 0; i < count; i++)
                {
                    var offset = pos[i] - center;
                    float distSq = offset.LengthSquared();
                    if (distSq <= PMath.FloatEpsilon) continue;
                    var dir = offset / MathF.Sqrt(distSq);
                    var tangent = dir - Vector3.Dot(dir, axis) * dir;
                    if (tangent.LengthSquared() <= PMath.FloatEpsilon) continue;
                    float falloff = MathF.Max(0f, 1f - distSq * invRadSq) * vortexStrength;
                    forces[i] += Vector3.Cross(Vector3.Normalize(tangent), axis) * falloff;
                }
            }
        }
    }

    sealed class TurbulenceForce : ForceGenerator
    {
        readonly float scale0, scale1, scale2, scale3;
        readonly Vector3 amount0, amount1, amount2, amount3;

        public TurbulenceForce(Kv kv) : base(kv)
        {
            scale0 = kv.Float("m_flNoiseCoordScale0", 1f);
            scale1 = kv.Float("m_flNoiseCoordScale1");
            scale2 = kv.Float("m_flNoiseCoordScale2");
            scale3 = kv.Float("m_flNoiseCoordScale3");
            amount0 = kv.Vec("m_vecNoiseAmount0", Vector3.One);
            amount1 = kv.Vec("m_vecNoiseAmount1", new Vector3(0.5f));
            amount2 = kv.Vec("m_vecNoiseAmount2", new Vector3(0.25f));
            amount3 = kv.Vec("m_vecNoiseAmount3", new Vector3(0.125f));
        }

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var pos = s.Particles.Vectors(Field.Position);
            for (int i = 0; i < s.Particles.Count; i++)
            {
                var p = pos[i];
                var f = amount0 * Noise.ValueVector3(p * scale0)
                      + amount1 * Noise.ValueVector3(p * scale1)
                      + amount2 * Noise.ValueVector3(p * scale2)
                      + amount3 * Noise.ValueVector3(p * scale3);
                forces[i] += f;
            }
        }
    }

    sealed class TimeVaryingForce : ForceGenerator
    {
        readonly float startLerpTime, endLerpTime;
        readonly Vector3 startingForce, endingForce;

        public TimeVaryingForce(Kv kv) : base(kv)
        {
            startLerpTime = kv.Float("m_flStartLerpTime");
            endLerpTime = kv.Float("m_flEndLerpTime", 10f);
            startingForce = kv.Vec("m_StartingForce");
            endingForce = kv.Vec("m_EndingForce");
        }

        public override void AddForces(ParticleSystem s, Vector3[] forces, float strength)
        {
            var created = s.Particles.Floats(Field.CreationTime);
            float sysAge = s.Age;
            float span = endLerpTime - startLerpTime;
            for (int i = 0; i < s.Particles.Count; i++)
            {
                float age = sysAge - created[i];
                float t = span != 0f ? Math.Clamp((age - startLerpTime) / span, 0f, 1f) : (age > endLerpTime ? 1f : 0f);
                forces[i] += Vector3.Lerp(startingForce, endingForce, t) * strength;
            }
        }
    }
}
