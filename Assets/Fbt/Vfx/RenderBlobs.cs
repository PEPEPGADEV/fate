using System;
using System.Numerics;

namespace Fbt.Vfx
{
    /// <summary>
    /// Port of Source 2 C_OP_RenderBlobs (VRF RenderBlobs).
    /// </summary>
    // shortcut: renders each metaball particle as a camera-facing soft droplet card sized by m_renderRadius
    // (tinted from m_hMaterial when blood-themed) instead of rebuilding a marching-cubes mesh every frame.
    public sealed class RenderBlobs : SpriteCard
    {
        const string DefaultBlobTexture = "materials/particle/particle_glow_01.vtex";

        readonly FloatInput cubeWidth, cutoffRadius, renderRadius;
        readonly int scaleCp;
        public readonly string MaterialPath;
        readonly Vector3 tint;

        public RenderBlobs(Kv kv) : base(kv, DefaultBlobTexture)
        {
            cubeWidth = kv.FloatInput("m_cubeWidth", 1f);
            cutoffRadius = kv.FloatInput("m_cutoffRadius", 3.3f);
            renderRadius = kv.FloatInput("m_renderRadius", 1.3f);
            scaleCp = Math.Clamp(kv.Int("m_nScaleCP", -1), -1, ParticleSystem.MaxControlPoints - 1);
            MaterialPath = kv.Str("m_hMaterial");
            tint = MaterialPath != null && MaterialPath.IndexOf("blood", StringComparison.OrdinalIgnoreCase) >= 0
                ? new Vector3(135f / 255f, 10f / 255f, 14f / 255f)
                : new Vector3(220f / 255f, 220f / 255f, 220f / 255f);
            kv.Ignore("m_nMinTesselation", "droplet card stand-in does not tessellate marching cubes");
            kv.Ignore("m_flMinDistance", "droplet card stand-in does not tessellate marching cubes");
            HasStaticUniforms = DynamicUniforms == DynamicUniformFlags.None;
        }

        internal override int ScaleControlPoint => scaleCp;

        protected override void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            SizeClampAndFade(u, false, 0f, 1000f, 2000f, 2000f);
            ViewAngleFade(u, false);
            u.uCenterOffset = Vector2.Zero;
            u.uOutline = false;
            u.uEdgeSoftness = new Vector2(1000f, -1000f);
        }

        public void FillRaw(ParticleSystem s, RenderContext ctx, ref CardInstance[] items, ref int outCount)
        {
            var b = s.Particles;
            int count = b.Count;
            if (count == 0) return;
            var scales = EvaluateScales(s, ctx, true);
            if (scales.Radius == 0f || scales.Alpha == 0f) return;

            float cutoff = cutoffRadius.Eval(s, 0);
            float radius = renderRadius.Eval(s, 0);
            _ = cubeWidth.Eval(s, 0);
            if (scaleCp >= 0)
            {
                var sc = s.ControlPointRef(scaleCp).Position;
                cutoff *= sc.Y;
                radius *= sc.Z;
            }
            radius = MathF.Min(radius, cutoff * 0.999f) * scales.Radius;
            if (cutoff < 0.01f || radius < 0.01f) return;

            int needed = outCount + count;
            if (items == null || items.Length < needed)
            {
                int cap = items == null || items.Length == 0 ? 64 : items.Length * 2;
                while (cap < needed) cap *= 2;
                Array.Resize(ref items, cap);
            }

            var view = ctx.ViewCamera;
            var pos = b.TryVectors(Field.Position);
            var cPos = b.ConstantVectors[(int)Field.Position];
            var alphas = b.TryFloats(Field.Alpha);
            float cAlpha = b.ConstantFloats[(int)Field.Alpha];
            float drawRadius = radius * 1.45f;
            float camBias = CameraBias;
            float camX = view.Location.X, camY = view.Location.Y, camZ = view.Location.Z;

            for (int i = count - 1; i >= 0; i--)
            {
                var color = BlendColor(tint, alphas != null ? alphas[i] : cAlpha, 1f, scales);
                if (color.W < 1f / 255f) continue;
                var p = pos != null ? pos[i] : cPos;
                if (camBias != 0f)
                {
                    float dx = camX - p.X, dy = camY - p.Y, dz = camZ - p.Z;
                    float l2 = dx * dx + dy * dy + dz * dz;
                    if (l2 > 0f) { float inv = camBias / MathF.Sqrt(l2); p = new Vector3(p.X + dx * inv, p.Y + dy * inv, p.Z + dz * inv); }
                }
                ref var dst = ref items[outCount++];
                dst.Position = p;
                dst.AxisU = view.Right;
                dst.AxisV = view.Up;
                dst.Color = color;
                dst.SheetInputs = Vector4.Zero;
                dst.Sequences = Vector2.Zero;
                dst.RotationRadius = new Vector4(0f, 0f, 0f, drawRadius);
                dst.FacingAxis = Vector3.UnitZ;
            }
        }
    }
}
