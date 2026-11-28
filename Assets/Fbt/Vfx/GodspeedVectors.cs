// Created by ChatGPT/Codex.
using System;
using System.Numerics;

namespace Fbt.Vfx
{
    sealed class RemapTransformToVector : Initializer
    {
        readonly Field field; readonly Vector3 min, max, outMin, outMax; readonly TransformInput input, local;
        readonly float start, end, bias; readonly string method; readonly bool offset, accelerate;
        public RemapTransformToVector(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Position); min = kv.Vec("m_vInputMin"); max = kv.Vec("m_vInputMax");
            outMin = kv.Vec("m_vOutputMin"); outMax = kv.Vec("m_vOutputMax"); input = kv.TransformInput("m_TransformInput", TransformInput.Cp0);
            var localData = kv.SubOrNull("m_LocalSpaceTransform");
            if (localData.HasValue && localData.Value.Str("m_nType", "PT_TYPE_INVALID") != "PT_TYPE_INVALID") local = kv.TransformInput("m_LocalSpaceTransform", TransformInput.Cp0);
            start = kv.Float("m_flStartTime", -1f); end = kv.Float("m_flEndTime", -1f); method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE");
            offset = kv.Bool("m_bOffset"); accelerate = kv.Bool("m_bAccelerate"); bias = kv.Float("m_flRemapBias", 0.5f);
        }
        public override ulong WrittenFields => Mask(field) | Mask(Field.PositionPrevious);
        internal static Vector3 Remap(Vector3 v, Vector3 min, Vector3 max, Vector3 a, Vector3 z) => new Vector3(
            Functions.RemapClamped(v.X, min.X, max.X, a.X, z.X), Functions.RemapClamped(v.Y, min.Y, max.Y, a.Y, z.Y), Functions.RemapClamped(v.Z, min.Z, max.Z, a.Z, z.Z));
        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsVector(field) && !Fields.IsScalar(field)) return;
            var a = outMin; var z = outMax;
            if (local != null) { var rotation = Quaternion.CreateFromRotationMatrix(local.Next(s)); a = Vector3.Transform(a, rotation); z = Vector3.Transform(z, rotation); }
            var value = Remap(input.Next(s).Translation, min, max, a, z);
            if (bias != 0.5f) value = new Vector3(Functions.Bias(Math.Clamp(value.X, 0f, 1f), bias), Functions.Bias(Math.Clamp(value.Y, 0f, 1f), bias), Functions.Bias(Math.Clamp(value.Z, 0f, 1f), bias));
            var b = s.Particles; var times = b.Floats(Field.CreationTime); var prev = b.Vectors(Field.PositionPrevious);
            bool scalar = Fields.IsScalar(field); var floats = scalar ? b.Floats(field) : null; var vectors = scalar ? null : b.Vectors(field);
            for (int i = first; i < b.Count; i++)
            {
                if (start != -1f && end != -1f && (times[i] < start || times[i] >= end)) continue;
                var current = scalar ? new Vector3(floats[i], 0f, 0f) : vectors[i];
                var result = Functions.ApplyVec(method, value, current, current, s.FrameTime);
                bool normalized = field == Field.Color || field == Field.GlowRgb || Fields.IsAlpha(field);
                if (normalized) result = Vector3.Clamp(result, Vector3.Zero, Vector3.One);
                else if (accelerate && !offset) result *= s.FrameTime;
                else if (offset)
                {
                    var delta = result;
                    result = current + delta;
                    if (field == Field.Position) prev[i] += delta;
                    if (accelerate) result *= 1f + s.FrameTime;
                }
                if (scalar) floats[i] = result.X;
                else vectors[i] = result;
            }
        }
    }

    sealed class RemapCPtoVector : Operator
    {
        readonly int cp, local; readonly Field field; readonly Vector3 min, max, outMin, outMax;
        readonly float start, end, interp; readonly string method; readonly bool offset, accelerate;
        sealed class State { public bool Started; public Vector3 Last; public float Start; }
        public RemapCPtoVector(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCPInput"); field = kv.Field("m_nFieldOutput", Field.Position); local = kv.Int("m_nLocalSpaceCP", -1);
            min = kv.Vec("m_vInputMin"); max = kv.Vec("m_vInputMax"); outMin = kv.Vec("m_vOutputMin"); outMax = kv.Vec("m_vOutputMax");
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"); offset = kv.Bool("m_bOffset"); accelerate = kv.Bool("m_bAccelerate");
            start = kv.Float("m_flStartTime", -1f); end = kv.Float("m_flEndTime", -1f); interp = kv.Float("m_flInterpRate");
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsVector(field)) return;
            var input = s.ControlPoint(cp).Position; var a = outMin; var z = outMax;
            if (local != -1) { var matrix = s.ControlPoint(local).Rotation; a = Vector3.TransformNormal(a, matrix); z = Vector3.TransformNormal(z, matrix); }
            float blend = 1f;
            if (interp > 0f)
            {
                var state = s.State<State>(this);
                if (!state.Started) { state.Started = true; state.Start = s.Age; state.Last = input; }
                else
                {
                    float until = state.Start + interp;
                    if (state.Last != input || s.Age > until) { state.Start = s.Age; state.Last = input; until = state.Start + interp; }
                    blend = Functions.RemapClamped(s.Age, state.Start, until, 0f, 1f);
                }
            }
            var value = RemapTransformToVector.Remap(input, min, max, a, z);
            var b = s.Particles; var values = b.Vectors(field); var initial = b.InitialVectors(field); var times = b.Floats(Field.CreationTime);
            bool position = field == Field.Position || field == Field.PositionPrevious; var prev = b.Vectors(Field.PositionPrevious);
            for (int i = 0; i < b.Count; i++)
            {
                if (start != -1f && end != -1f && (times[i] < start || times[i] >= end)) continue;
                var current = values[i];
                var result = method == "PARTICLE_SET_SCALE_CURRENT_VALUE" ? value * current.X
                    : method == "PARTICLE_SET_RAMP_CURRENT_VALUE" ? value * s.FrameTime + initial[i] : Functions.ApplyVec(method, value, initial[i], current, s.FrameTime);
                result = Vector3.Lerp(current, result, blend);
                if (field == Field.Color || field == Field.GlowRgb) result = Vector3.Clamp(result, Vector3.Zero, Vector3.One);
                if (!position) { values[i] = result; continue; }
                if (accelerate && !offset) { values[i] = result * s.FrameTime; continue; }
                var previous = prev[i];
                if (offset) { var delta = result; result = current + delta; previous += delta; } else previous = result;
                values[i] = accelerate ? result * (1f + s.FrameTime) : result; prev[i] = previous;
            }
        }
    }

    sealed class CreationNoise : Initializer
    {
        readonly Field field; readonly bool absolute, inverted;
        readonly float offset, min, max, timeScale, spaceScale, worldScale; readonly Vector3 spaceOffset;
        public CreationNoise(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius); absolute = kv.Bool("m_bAbsVal"); inverted = kv.Bool("m_bAbsValInv");
            offset = kv.Float("m_flOffset"); min = kv.Float("m_flOutputMin"); max = kv.Float("m_flOutputMax", 1f);
            timeScale = kv.Float("m_flNoiseScale", 0.1f); spaceScale = kv.Float("m_flNoiseScaleLoc", 0.001f);
            worldScale = kv.Float("m_flWorldTimeScale"); spaceOffset = kv.Vec("m_vecOffsetLoc");
        }
        public override ulong WrittenFields => Mask(field);
        public override void Initialize(ParticleSystem s, int first)
        {
            if (!Fields.IsScalar(field)) return;
            var b = s.Particles; var values = b.Floats(field); var pos = b.Vectors(Field.Position); var times = b.Floats(Field.CreationTime);
            float a = Fields.IsAngle(field) ? Functions.Deg(min) : min, z = Fields.IsAngle(field) ? Functions.Deg(max) : max;
            for (int i = first; i < b.Count; i++)
            {
                // shortcut: simulated collection time substitutes world time; upgrade with a shared VFX world clock.
                float time = (times[i] + offset) * timeScale + s.Age * 1000f * worldScale;
                float noise = Noise.Value3D((pos[i] + spaceOffset) * spaceScale + new Vector3(time));
                float scale = absolute ? 1f : 0.5f, value = absolute ? MathF.Abs(noise) : noise;
                if (inverted) value = 1f - value;
                value = a + (1f - scale) * (z - a) + scale * (z - a) * value;
                values[i] = Fields.IsAlpha(field) ? Math.Clamp(value, 0f, 1f) : value;
            }
        }
    }

    sealed class CreateInEpitrochoid : Initializer
    {
        readonly int x, y; readonly TransformInput transform; readonly FloatInput density, offset, radius1, radius2;
        readonly bool useCount, local, add;
        sealed class State { public int Count; }
        public CreateInEpitrochoid(Kv kv) : base(kv)
        {
            x = Math.Clamp(kv.Int("m_nComponent1"), -1, 2); y = Math.Clamp(kv.Int("m_nComponent2", 1), -1, 2);
            int cp = kv.Int("m_nControlPointNumber");
            transform = kv.TransformInput("m_TransformInput", (uint)cp < ParticleSystem.MaxControlPoints ? TransformInput.ControlPoint(cp, true) : TransformInput.Identity);
            density = kv.FloatInput("m_flParticleDensity", 10f);
            offset = kv.FloatInput("m_flOffset", 4f); radius1 = kv.FloatInput("m_flRadius1", 40f); radius2 = kv.FloatInput("m_flRadius2", 24f);
            useCount = kv.Bool("m_bUseCount"); local = kv.Bool("m_bUseLocalCoords"); add = kv.Bool("m_bOffsetExistingPos");
        }
        public override ulong WrittenFields => Mask(Field.Position) | Mask(Field.PositionPrevious);
        public override void Initialize(ParticleSystem s, int first)
        {
            var matrix = transform.Next(s); var state = s.State<State>(this); var b = s.Particles;
            var pos = b.Vectors(Field.Position); var prev = b.Vectors(Field.PositionPrevious); var times = b.Floats(Field.CreationTime);
            for (int i = first; i < b.Count; i++)
            {
                float rolling = radius2.Eval(s, i) + 1.1920929e-7f, outer = radius1.Eval(s, i) + rolling;
                float pen = offset.Eval(s, i), t = density.Eval(s, i) * (useCount ? state.Count++ : times[i]), angle = t / rolling * outer;
                var curve = Vector3.Zero;
                if (x >= 0) curve = Component(curve, x, MathF.Cos(t) * outer + MathF.Cos(angle) * pen);
                if (y >= 0) curve = Component(curve, y, MathF.Sin(t) * outer + MathF.Sin(angle) * pen);
                if (local) curve = Vector3.TransformNormal(curve, matrix);
                if (add) { pos[i] += curve; prev[i] += curve; } else pos[i] = prev[i] = matrix.Translation + curve;
            }
        }
        internal static Vector3 Component(Vector3 v, int c, float value) { if (c == 0) v.X = value; else if (c == 1) v.Y = value; else v.Z = value; return v; }
    }

    sealed class SetRandomControlPointPosition : PreEmissionOperator
    {
        readonly int cp, head; readonly Vector3 min, max; readonly bool world, orient; readonly FloatInput rate, interpolation;
        sealed class State { public bool Ready; public float Last = float.MinValue; public Vector3 Position; }
        public SetRandomControlPointPosition(Kv kv) : base(kv)
        {
            cp = kv.Int("m_nCP1", 1); min = kv.Vec("m_vecCPMinPos"); max = kv.Vec("m_vecCPMaxPos"); world = kv.Bool("m_bUseWorldLocation");
            head = kv.Int("m_nHeadLocation"); orient = kv.Bool("m_bOrient"); rate = kv.FloatInput("m_flReRandomRate", -1f); interpolation = kv.FloatInput("m_flInterpolation", 1f);
        }
        Vector3 Draw(ParticleSystem s) => min + (max - min) * new Vector3(s.Random.NextSeededTwice(), s.Random.NextSeededTwice(), s.Random.NextSeededTwice());
        public override void Operate(ParticleSystem s, float strength)
        {
            var state = s.State<State>(this);
            if (!state.Ready) { state.Ready = true; state.Position = Draw(s); if (world) s.SetControlPointPosition(cp, state.Position); }
            float t = interpolation.Eval(s), interval = rate.Eval(s);
            if (state.Last == float.MinValue) t = 1f;
            if (s.Age >= state.Last + interval) { state.Position = Draw(s); state.Last = interval < 0f ? float.MaxValue : s.Age; }
            var target = world ? state.Position : Vector3.Transform(state.Position, s.ControlPoint(head).Transform);
            s.SetControlPointPosition(cp, Vector3.Lerp(s.ControlPoint(cp).Position, target, t));
            if (!world && orient) { var frame = s.ControlPoint(head); s.SetControlPointOrientation(cp, frame.Forward, frame.Left, frame.Up); }
        }
    }

    sealed class PercentageBetweenTransforms : Operator
    {
        readonly Field field; readonly float min, max, outMin, outMax; readonly TransformInput start, end; readonly string method; readonly bool active, radial;
        public PercentageBetweenTransforms(Kv kv) : base(kv)
        {
            field = kv.Field("m_nFieldOutput", Field.Radius); min = kv.Float("m_flInputMin"); max = kv.Float("m_flInputMax", 1f);
            outMin = kv.Float("m_flOutputMin"); outMax = kv.Float("m_flOutputMax", 1f);
            // Created by ChatGPT/Codex: authored CP operators use CP1 as the default end point.
            bool legacy = kv.Str("_class") == "C_OP_PercentageBetweenCPs";
            start = kv.TransformInput("m_TransformStart", TransformInput.ControlPoint(kv.Int("m_nStartCP"), true));
            end = kv.TransformInput("m_TransformEnd", TransformInput.ControlPoint(kv.Int("m_nEndCP", legacy ? 1 : 0), true));
            method = kv.Str("m_nSetMethod", "PARTICLE_SET_REPLACE_VALUE"); active = kv.Bool("m_bActiveRange"); radial = kv.Bool("m_bRadialCheck", true);
            if (Fields.IsAlpha(field)) { outMin = Math.Clamp(outMin, 0f, 1f); outMax = Math.Clamp(outMax, 0f, 1f); }
        }
        public override void Operate(ParticleSystem s, float strength)
        {
            if (!Fields.IsScalar(field)) return;
            var a = start.Next(s).Translation; var z = end.Next(s).Translation; var axis = z - a; float length = axis.Length();
            var b = s.Particles; var pos = b.Vectors(Field.Position); var values = b.Floats(field); var initial = b.InitialFloats(field);
            for (int i = 0; i < b.Count; i++)
            {
                float p = radial ? (Vector3.Distance(pos[i], a) + 1.1920929e-7f) / (length + 1.1920929e-7f)
                    : axis.LengthSquared() < 1e-5f ? 0f : Vector3.Dot(axis, pos[i] - a) / axis.LengthSquared();
                if (active && (p < min || p > max)) continue;
                values[i] = Functions.Apply(method, Functions.RemapClamped(p, min, max, outMin, outMax), initial[i], values[i], s.FrameTime);
            }
        }
    }
}
