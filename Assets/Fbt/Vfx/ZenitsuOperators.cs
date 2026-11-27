// Created by ChatGPT/Codex. Ported from ValveResourceFormat (MIT).
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class OscillateVector : Operator
    {
        readonly Field output;
        readonly Vector3 rateMin, rateMax, frequencyMin, frequencyMax;
        readonly FloatInput multiplier, offset, rateScale;
        readonly bool proportional, proportionalWindow, offsetsPosition;
        readonly float startMin, startMax, endMin, endMax;

        public OscillateVector(Kv kv) : base(kv)
        {
            output = kv.Field("m_nField", Field.Position);
            rateMin = kv.Vec("m_RateMin"); rateMax = kv.Vec("m_RateMax");
            frequencyMin = kv.Vec("m_FrequencyMin", Vector3.One); frequencyMax = kv.Vec("m_FrequencyMax", Vector3.One);
            multiplier = kv.FloatInput("m_flOscMult", 2f); offset = kv.FloatInput("m_flOscAdd", 0.5f);
            rateScale = kv.FloatInput("m_flRateScale", 1f);
            proportional = kv.Bool("m_bProportional", true); proportionalWindow = kv.Bool("m_bProportionalOp", true);
            startMin = kv.Float("m_flStartTime_min"); startMax = kv.Float("m_flStartTime_max");
            endMin = kv.Float("m_flEndTime_min", 1f); endMax = kv.Float("m_flEndTime_max", 1f);
            offsetsPosition = kv.Bool("m_bOffset") && output == Field.Position;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(output)) return;
            var b = s.Particles;
            var values = b.Vectors(output);
            var previous = offsetsPosition ? b.Vectors(Field.PositionPrevious) : null;
            for (int i = 0; i < b.Count; i++)
            {
                float life = b.Floats(Field.LifeDuration)[i];
                if (life <= 0f) continue;
                int id = s.ParticleId(i);
                float normalized = PMath.NormalizedAge(s.ParticleAge(i), life);
                float time = proportionalWindow ? normalized : s.ParticleAge(i);
                if (time < s.Random.ForParticleBetween(id, 11, startMin, startMax)
                    || time >= s.Random.ForParticleBetween(id, 12, endMin, endMax)) continue;
                var rate = new Vector3(s.Random.ForParticleBetween(id, 3, rateMin.X, rateMax.X),
                    s.Random.ForParticleBetween(id, 7, rateMin.Y, rateMax.Y), s.Random.ForParticleBetween(id, 9, rateMin.Z, rateMax.Z));
                var frequency = new Vector3(s.Random.ForParticleBetween(id, 8, frequencyMin.X, frequencyMax.X),
                    s.Random.ForParticleBetween(id, 12, frequencyMin.Y, frequencyMax.Y), s.Random.ForParticleBetween(id, 15, frequencyMin.Z, frequencyMax.Z));
                float mult = multiplier.Eval(s, i), add = offset.Eval(s, i);
                var phase = proportional ? normalized * frequency * mult + new Vector3(add) : frequency * (mult * s.Age + add);
                var delta = rate * (strength * s.FrameTime * rateScale.Eval(s, i))
                    * new Vector3(PMath.SinPi(phase.X), PMath.SinPi(phase.Y), PMath.SinPi(phase.Z));
                var value = values[i] + delta;
                values[i] = output == Field.Color || output == Field.GlowRgb ? Vector3.Clamp(value, Vector3.Zero, Vector3.One) : value;
                if (previous != null) previous[i] += delta;
            }
        }
    }

    // Created by ChatGPT/Codex: the landing shockwave points its particle normals away from CP3.
    sealed class RemapDirectionToCPToVector : Operator
    {
        readonly int controlPoint;
        readonly Field output, strengthField;
        readonly float scale;
        readonly bool normalize;
        readonly Matrix4x4 rotation;

        public RemapDirectionToCPToVector(Kv kv) : base(kv)
        {
            controlPoint = kv.Int("m_nCP"); output = kv.Field("m_nFieldOutput", Field.Position);
            scale = kv.Float("m_flScale", 1f); normalize = kv.Bool("m_bNormalize");
            strengthField = kv.Field("m_nFieldStrength", Field.NoneDisabled);
            var axis = kv.Vec("m_vecOffsetAxis");
            float rot = Functions.Deg(kv.Float("m_flOffsetRot"));
            rotation = rot != 0f && axis.LengthSquared() > 1e-12f
                ? Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), rot) : Matrix4x4.Identity;
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(output)) return;
            var b = s.Particles; var positions = b.Vectors(Field.Position); var values = b.Vectors(output);
            var strengths = strengthField != Field.NoneDisabled && Fields.IsScalar(strengthField) ? b.Floats(strengthField) : null;
            var center = s.ControlPoint(controlPoint).Position;
            float factor = normalize ? scale : scale / Math.Max(1e-20f, s.PreviousStep);
            for (int i = 0; i < b.Count; i++)
            {
                var direction = Vector3.Transform(positions[i] - center, rotation);
                if (normalize)
                {
                    float lengthSquared = direction.LengthSquared();
                    direction = lengthSquared == 0f ? Vector3.Zero : direction / MathF.Sqrt(lengthSquared);
                }
                var value = direction * factor;
                values[i] = strengths != null ? Vector3.Lerp(values[i], value, Math.Clamp(strengths[i], 0f, 1f)) : value;
            }
        }
    }

    sealed class NormalLock : Operator
    {
        readonly int controlPoint;
        sealed class State { public bool HasPrevious; public Matrix4x4 Previous; }

        public NormalLock(Kv kv) : base(kv) => controlPoint = kv.Int("m_nControlPointNumber");

        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            var current = s.ControlPoint(controlPoint).Transform;
            if (!state.HasPrevious)
            {
                state.Previous = s.Age > s.FrameTime ? s.PreviousControlPoint(controlPoint).Transform : current;
                state.HasPrevious = true;
            }
            var delta = Matrix4x4.Invert(state.Previous, out var inverse) ? inverse * current : Matrix4x4.Identity;
            var normals = s.Particles.Vectors(Field.Normal);
            if (s.FrameTime > 0f)
                for (int i = 0; i < s.Particles.Count; i++)
                    normals[i] = Vector3.Lerp(normals[i], Vector3.TransformNormal(normals[i], delta), Math.Min(s.ParticleAge(i), s.FrameTime) / s.FrameTime);
            state.Previous = current;
        }
    }
}
