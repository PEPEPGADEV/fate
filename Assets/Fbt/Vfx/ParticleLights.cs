using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>One live particle light emitted by <see cref="RenderDeferredLight.Fill"/>.</summary>
    public struct LightInstance
    {
        public int ParticleId;
        public Vector3 Position;
        public Vector3 Direction;
        public Vector3 Color;
        public float Range;
        public float Intensity;
        public float SpotAngle;
        public float StartFalloff;
        public bool IsSpot;
    }

    /// <summary>
    /// C_OP_RenderDeferredLight (VRF RenderDeferredLight): follows up to <see cref="MaxLights"/>
    /// particles by id, producing a point light (or spot light along particle normal when
    /// <c>m_flLightDistance</c> is non-zero) for the view's light pool.
    /// </summary>
    public sealed class RenderDeferredLight : FunctionRenderer
    {
        public const int MaxLights = 64;

        public readonly float LightDistance;
        public readonly float StartFalloff;
        public readonly float SpotFoV;

        sealed class SystemState : IReusableState
        {
            public readonly int[] ParticleIds = new int[MaxLights];
            public readonly bool[] Allocated = new bool[MaxLights];
            public readonly bool[] Used = new bool[MaxLights];

            public void Reset()
            {
                Array.Clear(ParticleIds, 0, MaxLights);
                Array.Clear(Allocated, 0, MaxLights);
                Array.Clear(Used, 0, MaxLights);
            }
        }

        internal override void InitState(ParticleSystem s) => s.State<SystemState>(this);

        public RenderDeferredLight(Kv kv) : base(kv)
        {
            AllocateStateSlot();
            LightDistance = kv.Float("m_flLightDistance", 0f);
            StartFalloff = kv.Float("m_flStartFalloff", 0.25f);
            SpotFoV = kv.Float("m_flSpotFoV", 60f);
            // shortcut: projected light cookie textures are not applied (VRF RenderDeferredLight ignores m_hTexture too).
            kv.Ignore("m_hTexture", "projected light cookie texture is not applied");
        }

        public override void Restart(ParticleSystem s) => s.ResetState(this);

        /// <summary>Updates particle-id slots for <paramref name="s"/> and appends active lights into <paramref name="into"/>.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<LightInstance> into)
        {
            var st = s.State<SystemState>(this);
            Array.Clear(st.Used, 0, MaxLights);
            int usedCount = 0;

            if (!OnlyRenderInEffectsBloomPass && !OnlyRenderInEffectsWaterPass
                && !s.Disabled && Strength(s) > 0f && s.Particles.Count > 0)
            {
                var scales = EvaluateScales(s, ctx, false);
                var colorScale = new Vector4(scales.Color.X, scales.Color.Y, scales.Color.Z, 1f);
                var hsvShift = HsvShiftControlPoint >= 0 ? s.ControlPointRef(HsvShiftControlPoint).Position : Vector3.Zero;
                bool isSpot = LightDistance != 0f;

                var b = s.Particles;
                int count = b.Count;
                var ids = b.Floats(Field.ParticleId);
                var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
                var norms = isSpot ? b.TryVectors(Field.Normal) : null; var cNorm = b.ConstantVectors[(int)Field.Normal];
                var cols = b.TryVectors(Field.Color); var cCol = b.ConstantVectors[(int)Field.Color];
                var rads = b.TryFloats(Field.Radius); float cRad = b.ConstantFloats[(int)Field.Radius];
                var alphas = b.TryFloats(Field.Alpha); float cAlpha = b.ConstantFloats[(int)Field.Alpha];
                bool hasAlpha2 = Alpha2Field != Field.NoneDisabled && (int)Alpha2Field >= 0 && Fields.IsScalar(Alpha2Field);
                var alpha2Arr = hasAlpha2 ? b.TryFloats(Alpha2Field) : null;
                float cAlpha2 = hasAlpha2 ? b.ConstantFloats[(int)Alpha2Field] : 1f;

                for (int i = 0; i < count; i++)
                {
                    int pid = (int)ids[i];
                    int slot = ClaimSlot(st, pid);
                    if (slot < 0) continue;
                    if (!st.Used[slot]) { st.Used[slot] = true; usedCount++; }

                    float range = (rads != null ? rads[i] : cRad) * scales.Radius;
                    float alpha = (alphas != null ? alphas[i] : cAlpha) * (hasAlpha2 ? (alpha2Arr != null ? alpha2Arr[i] : cAlpha2) : 1f);
                    float intensity = range > 0f ? MathF.Max(0f, alpha * scales.Alpha) : 0f;
                    if (range > 0f && intensity > 0f)
                    {
                        var pCol = cols != null ? cols[i] : cCol;
                        var blended = ColorBlend.Apply(ColorBlendType, ColorBlend.ToWrappedBytes(pCol, 255f), colorScale);
                        var rgb = new Vector3(blended.X, blended.Y, blended.Z) / 255f;
                        if (HsvShiftControlPoint >= 0) rgb = ShiftHsv(rgb, hsvShift);

                        var dir = isSpot ? PMath.SafeNormalize(norms != null ? norms[i] : cNorm, Vector3.UnitX) : Vector3.UnitZ;
                        into.Add(new LightInstance
                        {
                            ParticleId = pid,
                            Position = pos != null ? pos[i] : cPos,
                            Direction = dir,
                            Color = rgb,
                            Range = range,
                            Intensity = intensity,
                            SpotAngle = SpotFoV,
                            StartFalloff = StartFalloff,
                            IsSpot = isSpot,
                        });
                    }
                    if (usedCount == MaxLights) break;
                }
            }

            if (usedCount < MaxLights)
            {
                for (int i = 0; i < MaxLights; i++)
                    if (st.Allocated[i] && !st.Used[i])
                        st.Allocated[i] = false;
            }
        }

        static int ClaimSlot(SystemState st, int particleId)
        {
            int free = -1;
            for (int i = 0; i < MaxLights; i++)
            {
                if (st.Allocated[i] && st.ParticleIds[i] == particleId) return i;
                if (!st.Allocated[i] && free < 0) free = i;
            }
            if (free < 0) return -1;
            st.Allocated[free] = true;
            st.ParticleIds[free] = particleId;
            return free;
        }

        static Vector3 ShiftHsv(Vector3 rgb, Vector3 shift)
        {
            if (shift == Vector3.Zero) return rgb;
            float max = MathF.Max(rgb.X, MathF.Max(rgb.Y, rgb.Z));
            float min = MathF.Min(rgb.X, MathF.Min(rgb.Y, rgb.Z));
            float d = max - min;
            float h = 0f;
            if (d > 1e-6f)
            {
                if (max == rgb.X) h = ((rgb.Y - rgb.Z) / d + (rgb.Y < rgb.Z ? 6f : 0f)) / 6f;
                else if (max == rgb.Y) h = ((rgb.Z - rgb.X) / d + 2f) / 6f;
                else h = ((rgb.X - rgb.Y) / d + 4f) / 6f;
            }
            float s = max > 1e-6f ? d / max : 0f;
            float v = max;
            h = (h + shift.X / 360f) % 1f;
            if (h < 0f) h += 1f;
            s = PMath.Saturate(s + shift.Y);
            v = PMath.Saturate(v + shift.Z);
            float h6 = h * 6f;
            int sector = (int)MathF.Floor(h6) % 6;
            float f = h6 - MathF.Floor(h6);
            float p = v * (1f - s), q = v * (1f - s * f), t = v * (1f - s * (1f - f));
            return sector switch
            {
                0 => new Vector3(v, t, p),
                1 => new Vector3(q, v, p),
                2 => new Vector3(p, v, t),
                3 => new Vector3(p, q, v),
                4 => new Vector3(t, p, v),
                _ => new Vector3(v, p, q),
            };
        }
    }

    /// <summary>VRF LightFalloff: <c>1 / (constant + linear*d + quadratic*d^2)</c> fitted to 50% and 0% distances.</summary>
    readonly struct LightFalloff
    {
        public readonly struct Cutoff
        {
            public readonly float Range, Offset;
            public Cutoff(float range, float offset) { Range = range; Offset = offset; }
        }

        public readonly float Constant, Linear, Quadratic;
        public LightFalloff(float constant, float linear, float quadratic) { Constant = constant; Linear = linear; Quadratic = quadratic; }
        public bool IsFinite => float.IsFinite(Constant) && float.IsFinite(Linear) && float.IsFinite(Quadratic);

        public static LightFalloff Solve(float fiftyDistance, float zeroDistance)
        {
            if (fiftyDistance > zeroDistance) zeroDistance = fiftyDistance + fiftyDistance;
            var fit = FitQuadratic(0f, 1f, fiftyDistance, 2f, zeroDistance, 256f);
            var (quadratic, linear, constant) = fit ?? (0f, 1f, 0f);
            float scale = 2f / (((quadratic * fiftyDistance + linear) * fiftyDistance) + constant);
            return new LightFalloff(constant * scale, linear * scale, quadratic * scale);
        }

        public Cutoff CutoffFor(Vector3 color)
        {
            if (Constant != 0f) return default;
            float range = 0f;
            float luminance = Vector3.Dot(color, ColorBlend.Luma);
            if (luminance > 0f)
            {
                float scale = 0.001f / luminance;
                var roots = SolveQuadratic(Quadratic * scale, Linear * scale, Constant * scale - 1f);
                if (roots.HasValue) range = MathF.Max(0f, MathF.Max(roots.Value.Item1, roots.Value.Item2));
            }
            return range > 0f
                ? new Cutoff(range, 1f / (range * range * Quadratic + (range * Linear + PMath.FloatEpsilon)))
                : default;
        }

        public float Evaluate(float distanceSquared, Cutoff cutoff)
        {
            distanceSquared = MathF.Max(1f, distanceSquared);
            float constant = Constant != 0f ? Constant : PMath.FloatEpsilon;
            float intensity = 1f / (constant + Linear * MathF.Sqrt(distanceSquared) + Quadratic * distanceSquared);
            if (cutoff.Offset != 0f) intensity = MathF.Max(0f, intensity - cutoff.Offset);
            if (cutoff.Range != 0f && !(distanceSquared < cutoff.Range * cutoff.Range)) return 0f;
            return intensity;
        }

        static (float A, float B, float C)? FitQuadratic(float x0, float y0, float x1, float y1, float x2, float y2)
        {
            if (x0 > x1) { (x0, y0, x1, y1) = (x1, y1, x0, y0); }
            if (x1 > x2) { (x1, y1, x2, y2) = (x2, y2, x1, y1); }
            if (x0 > x1) { (x0, y0, x1, y1) = (x1, y1, x0, y0); }
            float det = (x0 - x1) * (x0 - x2) * (x1 - x2);
            if (det == 0f) return null;
            float linearY1 = (x1 - x0) * (y2 - y0) / (x2 - x0) + y0;
            float blend = 0f;
            while (true)
            {
                float mid = linearY1 * blend + (1f - blend) * y1;
                float a = ((mid - y0) * x2 + (y0 - y2) * x1 + (y2 - mid) * x0) / det;
                float b = ((y0 - mid) * (x2 * x2) + (mid - y2) * (x0 * x0) + (x1 * x1) * (y2 - y0)) / det;
                float c = (((y0 * x2 - x0 * y2) * (x1 * x1) + (x0 * x2 * (x2 - x0)) * mid) + ((x0 * x0 * y2 - x2 * x2 * y0) * x1)) / det;
                float slope = a + a + b;
                bool turnsBack = y0 < y1 && y1 < y2 ? slope < 0f : y0 > y1 && y1 > y2 && slope > 0f;
                if (!turnsBack) return (a, b, c);
                blend += 0.05f;
                if (blend > 1f) return (a, b, c);
            }
        }

        static (float, float)? SolveQuadratic(float a, float b, float c)
        {
            if (a == 0f)
            {
                if (b != 0f) return (-c / b, -c / b);
                return c == 0f ? (0f, 0f) : ((float, float)?)null;
            }
            float disc = b * b - 4f * a * c;
            if (disc < 0f) return null;
            float root = MathF.Sqrt(disc);
            return ((root - b) / (a + a), (-b - root) / (a + a));
        }
    }

    /// <summary>
    /// C_OP_ControlpointLight (VRF ControlpointLight): lights particles into <see cref="Field.Color"/>
    /// from up to four point lights placed on control points; emits no scene light.
    /// </summary>
    sealed class ControlpointLight : Operator
    {
        const int LightCount = 4;

        readonly struct Light
        {
            public readonly int ControlPoint;
            public readonly Vector3 Offset;
            public readonly Vector3 Color;
            public readonly bool Dynamic;
            public readonly LightFalloff Falloff;

            public Light(int controlPoint, Vector3 offset, Vector3 color, bool dynamic, LightFalloff falloff)
            {
                ControlPoint = controlPoint; Offset = offset; Color = color; Dynamic = dynamic; Falloff = falloff;
            }
        }

        readonly float initialColorBias;
        readonly bool useNormal, halfLambert, clampLowerRange, clampUpperRange;
        readonly Light[] lights;

        public ControlpointLight(Kv kv) : base(kv)
        {
            initialColorBias = kv.Float("m_flScale", 0f);
            useNormal = kv.Bool("m_bUseNormal", false);
            halfLambert = kv.Bool("m_bUseHLambert", true);
            clampLowerRange = kv.Bool("m_bClampLowerRange", false);
            clampUpperRange = kv.Bool("m_bClampUpperRange", false);

            bool blackColorSlot = useNormal && halfLambert;
            var authored = new List<Light>(LightCount);
            for (int i = 1; i <= LightCount; i++)
            {
                bool isSpot = kv.Bool($"m_bLightType{i}", false);
                int cp = kv.Int($"m_nControlPoint{i}", 0);
                var offset = kv.Vec($"m_vecCPOffset{i}", Vector3.Zero);
                var color = kv.Color($"m_LightColor{i}", Vector3.Zero);
                bool dynamic = kv.Bool($"m_bLightDynamic{i}", false);
                float d50 = kv.Float($"m_LightFiftyDist{i}", 100f);
                float d0 = kv.Float($"m_LightZeroDist{i}", 200f);
                if (isSpot) continue;

                var light = new Light(cp, offset, blackColorSlot ? Vector3.Zero : color, !blackColorSlot && dynamic, LightFalloff.Solve(d50, d0));
                if (light.Color == Vector3.Zero && !light.Dynamic && light.Falloff.IsFinite) continue;
                authored.Add(light);
            }
            lights = authored.ToArray();
        }

        public override void Operate(ParticleSystem s, float strength)
        {
            var b = s.Particles;
            int count = b.Count;
            if (count == 0) return;

            int lightCount = lights.Length;
            Span<Vector3> controlPoints = stackalloc Vector3[lightCount];
            Span<Vector3> positions = stackalloc Vector3[lightCount];
            Span<Vector3> colors = stackalloc Vector3[lightCount];
            Span<LightFalloff.Cutoff> cutoffs = stackalloc LightFalloff.Cutoff[lightCount];

            for (int i = 0; i < lightCount; i++)
            {
                var light = lights[i];
                controlPoints[i] = s.ControlPointRef(light.ControlPoint).Position;
                positions[i] = controlPoints[i] + light.Offset;
                // shortcut: m_bLightDynamic uses neutral ambient white because Fbt.Vfx has no scene light probe sampler.
                colors[i] = light.Dynamic ? Vector3.One : light.Color;
                cutoffs[i] = light.Falloff.CutoffFor(colors[i]);
            }

            var particleColors = b.Vectors(Field.Color);
            var particlePositions = b.TryVectors(Field.Position);
            var cPos = b.ConstantVectors[(int)Field.Position];

            for (int p = 0; p < count; p++)
            {
                var color = particleColors[p];
                var pPos = particlePositions != null ? particlePositions[p] : cPos;
                var lit = color * initialColorBias;

                for (int i = 0; i < lightCount; i++)
                {
                    var toLight = positions[i] - pPos;
                    float intensity = lights[i].Falloff.Evaluate(toLight.LengthSquared(), cutoffs[i]);
                    if (useNormal)
                    {
                        var fromCp = pPos - controlPoints[i];
                        var normal = fromCp / MathF.Sqrt(MathF.Max(fromCp.LengthSquared(), PMath.FloatEpsilon));
                        intensity *= MathF.Max(0f, Vector3.Dot(normal, PMath.SafeNormalize(toLight)));
                    }
                    lit += colors[i] * intensity;
                }

                lit = MaxOrSecond(lit, clampLowerRange ? color : Vector3.Zero);
                var clamped = Vector3.Min(lit, clampUpperRange ? color : Vector3.One);
                particleColors[p] = BlendByStrength(color, clamped, strength);
            }
        }

        static Vector3 MaxOrSecond(Vector3 a, Vector3 b) =>
            new Vector3(a.X > b.X ? a.X : b.X, a.Y > b.Y ? a.Y : b.Y, a.Z > b.Z ? a.Z : b.Z);
    }
}
