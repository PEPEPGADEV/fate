using System;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>C_OP_StopAfterCPDuration: stops emission (with optional endcap or immediate clear) once Age reaches m_flDuration.</summary>
    sealed class StopAfterCPDuration : PreEmissionOperator
    {
        readonly FloatInput duration;
        readonly bool destroyImmediately, playEndCap;

        public StopAfterCPDuration(Kv kv) : base(kv)
        {
            duration = kv.FloatInput("m_flDuration", 0f);
            destroyImmediately = kv.Bool("m_bDestroyImmediately", false);
            playEndCap = kv.Bool("m_bPlayEndCap", true);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (s.EmissionStopped) return;
            float d = duration.Eval(s);
            if (d > 0f && s.Age >= d) s.StopEmission(destroyImmediately, playEndCap && !destroyImmediately);
        }
    }

    /// <summary>VRF NormalAlignToCP: sets particle normal to one axis of a transform at particle creation time.</summary>
    sealed class NormalAlignToCP : Initializer
    {
        readonly TransformInput transform;
        readonly Vector3 axis;

        public NormalAlignToCP(Kv kv) : base(kv)
        {
            transform = kv.TransformInput("m_transformInput", TransformInput.Cp0);
            axis = kv.Str("m_nControlPointAxis", "PARTICLE_CP_AXIS_X") switch
            {
                "PARTICLE_CP_AXIS_Y" => Vector3.UnitY,
                "PARTICLE_CP_AXIS_Z" => Vector3.UnitZ,
                "PARTICLE_CP_AXIS_NEGATIVE_X" => -Vector3.UnitX,
                "PARTICLE_CP_AXIS_NEGATIVE_Y" => -Vector3.UnitY,
                "PARTICLE_CP_AXIS_NEGATIVE_Z" => -Vector3.UnitZ,
                _ => Vector3.UnitX,
            };
        }

        public override ulong WrittenFields => 1UL << (int)Field.Normal;

        public override void Initialize(ParticleSystem s, int first)
        {
            var b = s.Particles;
            var normals = b.Vectors(Field.Normal);
            var times = b.Floats(Field.CreationTime);
            for (int i = first; i < b.Count; i++)
                normals[i] = Vector3.TransformNormal(axis, transform.AtTime(s, times[i]));
        }
    }

    /// <summary>VRF SetVectorAttributeToVectorExpression: combines two per-particle vector inputs and writes a vector attribute.</summary>
    sealed class SetVectorAttributeToVectorExpression : Operator
    {
        readonly string expression, method;
        readonly VectorInput input1, input2;
        readonly FloatInput lerp;
        readonly Field outputField;
        readonly bool normalizedOutput;

        public SetVectorAttributeToVectorExpression(Kv kv) : base(kv)
        {
            expression = kv.Str("m_nExpression", "VECTOR_EXPRESSION_ADD");
            input1 = kv.VectorInput("m_vInput1", Vector3.Zero);
            input2 = kv.VectorInput("m_vInput2", Vector3.Zero);
            lerp = kv.FloatInput("m_flLerp", 0f);
            outputField = kv.Field("m_nOutputField", Field.Normal);
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
            normalizedOutput = kv.Bool("m_bNormalizedOutput", false);
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(outputField)) return;
            var b = s.Particles;
            var outputs = b.Vectors(outputField);
            var initial = b.InitialVectors(outputField);
            float dt = s.FrameTime;
            bool clampUnit = outputField == Field.Color;
            for (int i = 0; i < b.Count; i++)
            {
                var a = input1.Eval(s, i);
                var c = input2.Eval(s, i);
                float t = lerp.Eval(s, i);
                var evaluated = Evaluate(a, c, t);
                var result = evaluated.HasValue ? evaluated.Value * strength : (i >= 4 ? outputs[i - 4] : Vector3.Zero);
                var value = Functions.ApplyVec(method, result, initial[i], outputs[i], dt);
                if (clampUnit) value = Vector3.Clamp(value, Vector3.Zero, Vector3.One);
                if (normalizedOutput)
                {
                    float len = value.Length();
                    value = len > PMath.FloatEpsilon ? value / len : Vector3.Zero;
                }
                outputs[i] = value;
            }
        }

        Vector3? Evaluate(Vector3 a, Vector3 b, float t) => expression switch
        {
            "VECTOR_EXPRESSION_ADD" => a + b,
            "VECTOR_EXPRESSION_SUBTRACT" => a - b,
            "VECTOR_EXPRESSION_MUL" => a * b,
            "VECTOR_EXPRESSION_DIVIDE" => a / new Vector3(NonZero(b.X), NonZero(b.Y), NonZero(b.Z)),
            "VECTOR_EXPRESSION_INPUT_1" => a,
            "VECTOR_EXPRESSION_MIN" => Vector3.Min(a, b),
            "VECTOR_EXPRESSION_MAX" => Vector3.Max(a, b),
            "VECTOR_EXPRESSION_CROSSPRODUCT" => Vector3.Cross(a, b),
            "VECTOR_EXPRESSION_LERP" => Vector3.Lerp(a, b, Math.Clamp(t, 0f, 1f)),
            _ => null,
        };

        static float NonZero(float value) => MathF.Abs(value) < 1e-12f ? (value < 0f ? -PMath.FloatEpsilon : PMath.FloatEpsilon) : value;
    }
}
