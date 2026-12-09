using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>One live projected decal box emitted by <see cref="RenderProjected.Fill"/> in Source space.</summary>
    public struct ProjectedDecalInstance
    {
        public int MaterialIndex;
        /// <summary>Box center in Source units.</summary>
        public Vector3 Center;
        /// <summary>Box right axis (U), scaled by decal width in Source units.</summary>
        public Vector3 AxisX;
        /// <summary>Box top axis (V), scaled by decal width in Source units.</summary>
        public Vector3 AxisY;
        /// <summary>Box projection axis (pointing out of surface), scaled by projection depth in Source units.</summary>
        public Vector3 AxisZ;
        /// <summary>Blended RGBA tint in 0–1.</summary>
        public Vector4 Color;
        public bool FlipHorizontal;
    }

    /// <summary>
    /// C_OP_RenderProjected (VRF RenderProjected): renders each particle as a depth-projected decal box
    /// as wide as the particle, projecting along its normal (<c>m_bOrientToNormal</c>) or straight down.
    /// </summary>
    public sealed class RenderProjected : FunctionRenderer
    {
        public readonly string[] Materials;
        public readonly bool FlipHorizontal;
        public readonly bool OrientToNormal;
        public readonly bool DepthControls;
        public readonly float MinProjectionDepth;
        public readonly float MaxProjectionDepth;
        public readonly FloatInput MaterialSelection;
        public readonly bool ProjectWorld;

        public RenderProjected(Kv kv) : base(kv)
        {
            var list = new List<string>();
            foreach (var entry in kv.List("m_vecProjectedMaterials"))
            {
                var item = new Kv(entry as Dictionary<string, object>);
                var path = item.Str("m_hMaterial");
                list.Add(string.IsNullOrEmpty(path) ? null : path.ToLowerInvariant());
            }
            var singleMat = kv.Str("m_hProjectedMaterial");
            if (list.Count == 0 && !string.IsNullOrEmpty(singleMat))
                list.Add(singleMat.ToLowerInvariant());
            Materials = list.ToArray();

            FlipHorizontal = kv.Bool("m_bFlipHorizontal", false);
            OrientToNormal = kv.Bool("m_bOrientToNormal", false);
            DepthControls = kv.Bool("m_bEnableProjectedDepthControls", false);
            MinProjectionDepth = kv.Float("m_flMinProjectionDepth", -128f);
            MaxProjectionDepth = kv.Float("m_flMaxProjectionDepth", 128f);
            MaterialSelection = kv.FloatInput("m_flMaterialSelection", 0f);
            ProjectWorld = kv.Bool("m_bProjectWorld", true);

            // shortcut: depth-buffer decals project onto all scene depth geometry; world/character/water layers and per-decal MaterialVars/sheets are not separated.
            kv.Ignore("m_bProjectCharacter", "depth-buffer decals project onto scene depth without per-layer filtering");
            kv.Ignore("m_bProjectWater", "depth-buffer decals project onto scene depth without per-layer filtering");
            kv.Ignore("m_flAnimationTimeScale", "projected decals do not animate sprite sheets");
            kv.Ignore("m_MaterialVars", "projected decal materials do not bind per-decal dynamic material variables");
        }

        public bool Draws(ParticleSystem s) =>
            Materials.Length > 0 && ProjectWorld
            && !OnlyRenderInEffectsBloomPass && !OnlyRenderInEffectsWaterPass
            && !s.Disabled && Strength(s) > 0f && s.Particles.Count > 0;

        /// <summary>Appends one projected decal box per visible particle into <paramref name="into"/>.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<ProjectedDecalInstance> into)
        {
            if (!Draws(s)) return;

            var scales = EvaluateScales(s, ctx, false);
            var b = s.Particles;
            int count = b.Count;
            var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
            var norms = OrientToNormal ? b.TryVectors(Field.Normal) : null; var cNorm = b.ConstantVectors[(int)Field.Normal];
            var cols = b.TryVectors(Field.Color); var cCol = b.ConstantVectors[(int)Field.Color];
            var rads = b.TryFloats(Field.Radius); float cRad = b.ConstantFloats[(int)Field.Radius];
            var rolls = b.TryFloats(Field.Roll); float cRoll = b.ConstantFloats[(int)Field.Roll];
            var alphas = b.TryFloats(Field.Alpha); float cAlpha = b.ConstantFloats[(int)Field.Alpha];
            bool hasAlpha2 = Alpha2Field != Field.NoneDisabled && (int)Alpha2Field >= 0 && Fields.IsScalar(Alpha2Field);
            var alpha2Arr = hasAlpha2 ? b.TryFloats(Alpha2Field) : null;
            float cAlpha2 = hasAlpha2 ? b.ConstantFloats[(int)Alpha2Field] : 1f;

            for (int i = 0; i < count; i++)
            {
                float width = (rads != null ? rads[i] : cRad) * scales.Radius * 2f;
                if (width <= 0f) continue;

                int matIdx = Math.Clamp((int)MaterialSelection.Eval(s, i), 0, Materials.Length - 1);
                if (string.IsNullOrEmpty(Materials[matIdx])) continue;

                float alpha = (alphas != null ? alphas[i] : cAlpha) * (hasAlpha2 ? (alpha2Arr != null ? alpha2Arr[i] : cAlpha2) : 1f);
                byte alphaByte = (byte)(int)(alpha * 255f);
                var pCol = cols != null ? cols[i] : cCol;
                var tint = ColorBlend.Apply(ColorBlendType, ColorBlend.ToWrappedBytes(pCol, alphaByte), scales.Color) / 255f;
                if (tint.W <= 1e-4f) continue;

                var pPos = pos != null ? pos[i] : cPos;
                var pNorm = OrientToNormal ? (norms != null ? norms[i] : cNorm) : Vector3.UnitZ;
                float roll = scales.Roll * (rolls != null ? rolls[i] : cRoll);
                BuildBox(pPos, pNorm, width, roll, out var center, out var axisX, out var axisY, out var axisZ);

                into.Add(new ProjectedDecalInstance
                {
                    MaterialIndex = matIdx,
                    Center = center,
                    AxisX = axisX,
                    AxisY = axisY,
                    AxisZ = axisZ,
                    Color = tint,
                    FlipHorizontal = FlipHorizontal,
                });
            }
        }

        /// <summary>VRF RenderProjected.DecalBox + ProjectedDecalSystem.CreateBoxTransform.</summary>
        void BuildBox(Vector3 position, Vector3 particleNormal, float width, float roll,
            out Vector3 center, out Vector3 axisX, out Vector3 axisY, out Vector3 axisZ)
        {
            var normal = OrientToNormal ? particleNormal : Vector3.UnitZ;
            var top = OrientToNormal
                ? Vector3.Cross(normal.Y > 0.99f ? Vector3.UnitX : Vector3.UnitY, normal)
                : -Vector3.UnitX;

            normal = normal.LengthSquared() > 1e-8f ? Vector3.Normalize(normal) : Vector3.UnitZ;

            center = position;
            float depth = width;
            if (DepthControls)
            {
                center += normal * ((MinProjectionDepth + MaxProjectionDepth) * 0.5f);
                depth = MathF.Max(MaxProjectionDepth - MinProjectionDepth, 1f);
            }

            var up = roll != 0f ? Vector3.Transform(top, Quaternion.CreateFromAxisAngle(normal, -roll)) : top;
            axisZ = normal;
            axisY = up - axisZ * Vector3.Dot(up, axisZ);
            if (axisY.LengthSquared() > 1e-8f)
            {
                axisY = Vector3.Normalize(axisY);
            }
            else
            {
                var reference = MathF.Abs(axisZ.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX;
                axisY = Vector3.Normalize(Vector3.Cross(axisZ, reference));
            }
            axisX = Vector3.Cross(axisY, axisZ);

            axisX *= width;
            axisY *= width;
            axisZ *= depth;
        }
    }
}
