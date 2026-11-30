using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
    // Renderer enums spell the Source names so Kv.Enum reads them as stored (VRF Particles/Enums).
    public enum ParticleBlendMode
    {
        PARTICLE_OUTPUT_BLEND_MODE_ALPHA, PARTICLE_OUTPUT_BLEND_MODE_ADD, PARTICLE_OUTPUT_BLEND_MODE_BLEND_ADD,
        PARTICLE_OUTPUT_BLEND_MODE_HALF_BLEND_ADD, PARTICLE_OUTPUT_BLEND_MODE_NEG_HALF_BLEND_ADD,
        PARTICLE_OUTPUT_BLEND_MODE_MOD2X, PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN,
    }

    public enum ParticleOrientation
    {
        PARTICLE_ORIENTATION_SCREEN_ALIGNED, PARTICLE_ORIENTATION_SCREEN_Z_ALIGNED, PARTICLE_ORIENTATION_WORLD_Z_ALIGNED,
        PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL, PARTICLE_ORIENTATION_SCREENALIGN_TO_PARTICLE_NORMAL,
        PARTICLE_ORIENTATION_FULL_3AXIS_ROTATION,
    }

    public enum ParticleColorBlendType
    {
        PARTICLE_COLOR_BLEND_MULTIPLY, PARTICLE_COLOR_BLEND_MULTIPLY2X, PARTICLE_COLOR_BLEND_DIVIDE, PARTICLE_COLOR_BLEND_ADD,
        PARTICLE_COLOR_BLEND_SUBTRACT, PARTICLE_COLOR_BLEND_MOD2X, PARTICLE_COLOR_BLEND_SCREEN, PARTICLE_COLOR_BLEND_MAX,
        PARTICLE_COLOR_BLEND_MIN, PARTICLE_COLOR_BLEND_REPLACE, PARTICLE_COLOR_BLEND_AVERAGE, PARTICLE_COLOR_BLEND_NEGATE,
        PARTICLE_COLOR_BLEND_LUMINANCE,
    }

    public enum SpriteCardTextureType
    {
        SPRITECARD_TEXTURE_DIFFUSE, SPRITECARD_TEXTURE_ZOOM, SPRITECARD_TEXTURE_1D_COLOR_LOOKUP, SPRITECARD_TEXTURE_UVDISTORTION,
        SPRITECARD_TEXTURE_UVDISTORTION_ZOOM, SPRITECARD_TEXTURE_NORMALMAP, SPRITECARD_TEXTURE_ANIMMOTIONVEC,
        SPRITECARD_TEXTURE_SPHERICAL_HARMONICS_A, SPRITECARD_TEXTURE_SPHERICAL_HARMONICS_B, SPRITECARD_TEXTURE_SPHERICAL_HARMONICS_C,
        SPRITECARD_TEXTURE_DEPTH, SPRITECARD_TEXTURE_ILLUMINATION_GRADIENT,
    }

    public enum SpriteCardTextureChannel
    {
        SPRITECARD_TEXTURE_CHANNEL_MIX_RGB, SPRITECARD_TEXTURE_CHANNEL_MIX_RGBA, SPRITECARD_TEXTURE_CHANNEL_MIX_A,
        SPRITECARD_TEXTURE_CHANNEL_MIX_RGB_A, SPRITECARD_TEXTURE_CHANNEL_MIX_RGB_ALPHAMASK, SPRITECARD_TEXTURE_CHANNEL_MIX_RGB_RGBMASK,
        SPRITECARD_TEXTURE_CHANNEL_MIX_RGBA_RGBALPHA, SPRITECARD_TEXTURE_CHANNEL_MIX_A_RGBALPHA, SPRITECARD_TEXTURE_CHANNEL_MIX_RGB_A_RGBALPHA,
        SPRITECARD_TEXTURE_CHANNEL_MIX_R, SPRITECARD_TEXTURE_CHANNEL_MIX_G, SPRITECARD_TEXTURE_CHANNEL_MIX_B,
        SPRITECARD_TEXTURE_CHANNEL_MIX_RALPHA, SPRITECARD_TEXTURE_CHANNEL_MIX_GALPHA, SPRITECARD_TEXTURE_CHANNEL_MIX_BALPHA,
    }

    public enum ParticleTextureLayerBlendType
    {
        SPRITECARD_TEXTURE_BLEND_MULTIPLY, SPRITECARD_TEXTURE_BLEND_MOD2X, SPRITECARD_TEXTURE_BLEND_REPLACE, SPRITECARD_TEXTURE_BLEND_ADD,
        SPRITECARD_TEXTURE_BLEND_SUBTRACT, SPRITECARD_TEXTURE_BLEND_AVERAGE, SPRITECARD_TEXTURE_BLEND_LUMINANCE,
    }

    public enum SpriteCardPerParticleScale
    {
        SPRITECARD_TEXTURE_PP_SCALE_NONE, SPRITECARD_TEXTURE_PP_SCALE_PARTICLE_AGE, SPRITECARD_TEXTURE_PP_SCALE_ANIMATION_FRAME,
        SPRITECARD_TEXTURE_PP_SCALE_SHADER_EXTRA_DATA1, SPRITECARD_TEXTURE_PP_SCALE_SHADER_EXTRA_DATA2, SPRITECARD_TEXTURE_PP_SCALE_PARTICLE_ALPHA,
        SPRITECARD_TEXTURE_PP_SCALE_SHADER_RADIUS, SPRITECARD_TEXTURE_PP_SCALE_ROLL, SPRITECARD_TEXTURE_PP_SCALE_YAW,
        SPRITECARD_TEXTURE_PP_SCALE_PITCH, SPRITECARD_TEXTURE_PP_SCALE_RANDOM, SPRITECARD_TEXTURE_PP_SCALE_NEG_RANDOM,
        SPRITECARD_TEXTURE_PP_SCALE_RANDOM_TIME, SPRITECARD_TEXTURE_PP_SCALE_NEG_RANDOM_TIME,
    }

    public enum ParticleDepthFeatheringMode { PARTICLE_DEPTH_FEATHERING_OFF, PARTICLE_DEPTH_FEATHERING_ON_OPTIONAL, PARTICLE_DEPTH_FEATHERING_ON_REQUIRED }

    public enum ParticleLightingQuality
    {
        PARTICLE_LIGHTING_PER_PIXEL = -1, PARTICLE_LIGHTING_PER_PARTICLE, PARTICLE_LIGHTING_PER_VERTEX, PARTICLE_LIGHTING_OVERRIDE_POSITION,
        PARTICLE_LIGHTING_OVERRIDE_COLOR, PARTICLE_LIGHTING_ADD_EXTRA_LIGHT,
    }

    public enum ParticleAnimationType { ANIMATION_TYPE_FIXED_RATE, ANIMATION_TYPE_FIT_LIFETIME, ANIMATION_TYPE_MANUAL_FRAMES }

    public enum ParticleSortingChoiceList { PARTICLE_SORTING_NEAREST, PARTICLE_SORTING_CREATION_TIME }

    public enum ParticleAlphaReferenceType
    {
        PARTICLE_ALPHA_REFERENCE_ALPHA_ALPHA, PARTICLE_ALPHA_REFERENCE_OPAQUE_ALPHA, PARTICLE_ALPHA_REFERENCE_ALPHA_OPAQUE,
        PARTICLE_ALPHA_REFERENCE_OPAQUE_OPAQUE,
    }

    public enum ParticleSequenceCropOverride
    {
        PARTICLE_SEQUENCE_CROP_OVERRIDE_DEFAULT = -1, PARTICLE_SEQUENCE_CROP_OVERRIDE_FORCE_OFF, PARTICLE_SEQUENCE_CROP_OVERRIDE_FORCE_ON,
    }

    public enum BlurFilterType { BLURFILTER_GAUSSIAN, BLURFILTER_BOX }

    public enum ParticleFogType { PARTICLE_FOG_GAME_DEFAULT, PARTICLE_FOG_ENABLED, PARTICLE_FOG_DISABLED }

    /// <summary>A camera in Source space: where it is and the billboard axes cards turn to (VRF Camera).</summary>
    public struct RenderView
    {
        public Vector3 Location, Forward, Right, Up;
        /// <summary>The projection's y scale (VRF ProjectionMatrix.M22), for screen-size tessellation.</summary>
        public float ProjectionM22;
        public Vector2 WindowSize;

        /// <summary>VRF ParticleScreenSpaceView: from the origin looking down -Z, +X to the left, +Y down.</summary>
        public static RenderView ScreenSpace(Vector2 windowSize) => new RenderView
        {
            Location = Vector3.Zero, Forward = -Vector3.UnitZ, Right = -Vector3.UnitX, Up = -Vector3.UnitY,
            ProjectionM22 = 2f / ScreenSpaceSize(windowSize).Y, WindowSize = windowSize,
        };

        /// <summary>The screen-space view's box: 200 units fitted to cover a 16:9 frame (full width, height).</summary>
        public static Vector2 ScreenSpaceSize(Vector2 windowSize)
        {
            float aspect = windowSize.X / windowSize.Y;
            return new Vector2(200f * Math.Min(1f, aspect / (16f / 9f)), 200f * Math.Min(1f, 16f / 9f / aspect));
        }

        /// <summary>VRF GetScreenAlignedExtentScale.</summary>
        public static Vector2 ScreenAlignedExtentScale(Vector2 windowSize)
        {
            float aspect = windowSize.X / windowSize.Y;
            return aspect > 16f / 9f ? new Vector2(1f, 16f / 9f / aspect) : new Vector2(aspect / (16f / 9f), 1f);
        }
    }

    /// <summary>What a draw needs besides the system: the cameras, the effect's distance fade, the sheets.</summary>
    public sealed class RenderContext
    {
        /// <summary>The scene camera: sorting, visibility inputs, fades.</summary>
        public RenderView Camera;
        /// <summary>Set while drawing a screen-space system: the fixed view its cards turn to.</summary>
        public RenderView? ScreenSpaceView;
        /// <summary>The effect's alpha from its root's draw distance fade (VRF ParticleSceneNode.DrawAlpha).</summary>
        public float EffectAlpha = 1f;
        public readonly SheetCache Sheets = new SheetCache();
        /// <summary>The sheet a texture path carries, or null.</summary>
        public Func<string, SpriteSheet> SheetOf = _ => null;

        public RenderView ViewCamera => ScreenSpaceView ?? Camera;
    }

    /// <summary>VRF ParticleColorBlend: a particle colour combined with the renderer's colour scale, in bytes.</summary>
    public static class ColorBlend
    {
        static readonly Vector3 White = new Vector3(255f);

        public static Vector3 ConvertScale(ParticleColorBlendType type, Vector3 scale) => type switch
        {
            ParticleColorBlendType.PARTICLE_COLOR_BLEND_MULTIPLY2X or ParticleColorBlendType.PARTICLE_COLOR_BLEND_MOD2X => scale * 2f,
            ParticleColorBlendType.PARTICLE_COLOR_BLEND_ADD or ParticleColorBlendType.PARTICLE_COLOR_BLEND_SUBTRACT
                or ParticleColorBlendType.PARTICLE_COLOR_BLEND_MAX or ParticleColorBlendType.PARTICLE_COLOR_BLEND_MIN
                or ParticleColorBlendType.PARTICLE_COLOR_BLEND_REPLACE or ParticleColorBlendType.PARTICLE_COLOR_BLEND_AVERAGE => scale * 255f,
            ParticleColorBlendType.PARTICLE_COLOR_BLEND_SCREEN => Vector3.One - scale,
            _ => scale,
        };

        public static Vector4 Apply(ParticleColorBlendType type, Vector4 color, Vector4 scale)
        {
            var c = new Vector3(color.X, color.Y, color.Z);
            var s = new Vector3(scale.X, scale.Y, scale.Z);
            var rgb = type switch
            {
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_DIVIDE => FiniteOrZero(c / s),
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_ADD => c + s,
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_SUBTRACT => c - s,
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_SCREEN => White - (White - c) * s,
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_MAX => Vector3.Max(c, s),
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_MIN => Vector3.Min(c, s),
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_REPLACE => s,
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_AVERAGE => (c + s) * 0.5f,
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_NEGATE => White - c * s,
                ParticleColorBlendType.PARTICLE_COLOR_BLEND_LUMINANCE => Vector3.Dot(s, Luma) * c,
                _ => c * s,
            };
            return Vector4.Clamp(new Vector4(rgb, color.W * scale.W), Vector4.Zero, new Vector4(255f));
        }

        /// <summary>VRF MathUtils.LuminanceWeights (BT.709-1).</summary>
        public static readonly Vector3 Luma = new Vector3(0.2125f, 0.7154f, 0.0721f);

        static Vector3 FiniteOrZero(Vector3 v) => new Vector3(float.IsFinite(v.X) ? v.X : 0f, float.IsFinite(v.Y) ? v.Y : 0f, float.IsFinite(v.Z) ? v.Z : 0f);

        public static Vector4 ToBytes(Vector3 color, float alpha) =>
            Vector4.Clamp(new Vector4(color, alpha), Vector4.Zero, Vector4.One) * 255f;

        /// <summary>Truncated to bytes without a clamp, so a channel past 1 wraps; alpha as given.</summary>
        public static Vector4 ToWrappedBytes(Vector3 color, float alpha)
        {
            var b = color * 255f;
            return new Vector4((byte)(int)b.X, (byte)(int)b.Y, (byte)(int)b.Z, alpha);
        }
    }

    /// <summary>VRF ParticleVisibilityInputs: scales alpha and radius by how the camera sees a control point (no occlusion query).</summary>
    public sealed class VisibilityInputs
    {
        public readonly float CameraBias;
        readonly int controlPoint = -1;
        readonly float proxyRadius = 1f, inputMin, inputMax = 1f, distanceInputMin, distanceInputMax, dotInputMin, dotInputMax;
        readonly bool dotControlPointAngles = true, dotCameraAngles;
        readonly float alphaScaleMin, alphaScaleMax = 1f, radiusScaleMin = 1f, radiusScaleMax = 1f, radiusScaleFovBase;

        public VisibilityInputs() { }

        public VisibilityInputs(Kv kv)
        {
            CameraBias = kv.Float("m_flCameraBias");
            controlPoint = kv.Int("m_nCPin", -1);
            proxyRadius = kv.Float("m_flProxyRadius", 1f);
            inputMin = kv.Float("m_flInputMin");
            inputMax = kv.Float("m_flInputMax", 1f);
            distanceInputMin = kv.Float("m_flDistanceInputMin");
            distanceInputMax = kv.Float("m_flDistanceInputMax");
            dotInputMin = kv.Float("m_flDotInputMin");
            dotInputMax = kv.Float("m_flDotInputMax");
            dotControlPointAngles = kv.Bool("m_bDotCPAngles", true);
            dotCameraAngles = kv.Bool("m_bDotCameraAngles");
            alphaScaleMin = kv.Float("m_flAlphaScaleMin");
            alphaScaleMax = kv.Float("m_flAlphaScaleMax", 1f);
            radiusScaleMin = kv.Float("m_flRadiusScaleMin", 1f);
            radiusScaleMax = kv.Float("m_flRadiusScaleMax", 1f);
            radiusScaleFovBase = kv.Float("m_flRadiusScaleFOVBase");
            kv.Ignore("m_bRightEye", "VR right-eye visibility query");
        }

        public bool ScalesWithView => controlPoint >= 0 || radiusScaleFovBase > 0f;

        public (float alpha, float radius) Evaluate(ParticleSystem s, in RenderView camera)
        {
            if (controlPoint < 0 && radiusScaleFovBase <= 0f) return (1f, 1f);
            float visibility = 1f;
            if (controlPoint >= 0)
            {
                var point = s.ControlPoint(controlPoint);
                var toPoint = point.Position - camera.Location;
                // VRF: the query result counts as fully visible; the proxy radius remap still applies.
                if (inputMin != inputMax) visibility = PMath.RemapValClamped(proxyRadius, inputMin, inputMax, 0f, 1f);
                if (dotInputMin != dotInputMax)
                {
                    var from = dotCameraAngles ? camera.Forward : PMath.SafeNormalize(toPoint, Vector3.Zero, 0f);
                    var to = dotControlPointAngles ? point.Forward : PMath.SafeNormalize(-toPoint, Vector3.Zero, 0f);
                    visibility *= PMath.RemapValClamped(Vector3.Dot(from, to), dotInputMin, dotInputMax, 0f, 1f);
                }
                if (distanceInputMin != distanceInputMax)
                    visibility *= PMath.RemapValClamped(toPoint.Length(), distanceInputMin, distanceInputMax, 0f, 1f);
            }
            return (PMath.Lerp(alphaScaleMin, alphaScaleMax, visibility), PMath.Lerp(radiusScaleMin, radiusScaleMax, visibility));
        }
    }

    // ---------------- Sprites ----------------

    /// <summary>One sprite card (VRF RenderSprites.CardInstance); the shader expands it into four corners.</summary>
    public struct CardInstance
    {
        public Vector3 Position, AxisU, AxisV;
        public Vector4 Color;
        /// <summary>Random value, shader extra data 1, sheet age, shader extra data 2.</summary>
        public Vector4 SheetInputs;
        public Vector2 Sequences;
        /// <summary>Roll, yaw, pitch, radius before the size clamp.</summary>
        public Vector4 RotationRadius;
        public Vector3 FacingAxis;
    }

    /// <summary>C_OP_RenderSprites (VRF RenderSprites).</summary>
    public sealed class RenderSprites : SpriteCard
    {
        readonly FloatInput minSize, maxSize, startFadeSize, endFadeSize, sequenceOverride;
        readonly bool distanceAlpha, softEdges, useYawWithNormalAligned, sequenceNumbersAreRawIndices, outline;
        readonly float edgeSoftnessStart, edgeSoftnessEnd;
        public readonly ParticleOrientation Orientation;
        readonly Vector4 outlineColor = Vector4.One, outlineRanges = new Vector4(0.5f, 0.7f, 0.6f, 0.8f);

        public RenderSprites(Kv kv, int behaviorVersion) : base(kv, "materials/particle/base_sprite.vtex")
        {
            if (behaviorVersion < 10) AgeAnimationType = ParticleAnimationType.ANIMATION_TYPE_FIXED_RATE;
            Orientation = (ParticleOrientation)Math.Clamp((int)kv.Enum("m_nOrientationType", ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_ALIGNED), 0, 5);
            useYawWithNormalAligned = kv.Bool("m_bUseYawWithNormalAligned");
            sequenceOverride = kv.FloatInput("m_nSequenceOverride", -1f);
            sequenceNumbersAreRawIndices = kv.Bool("m_bSequenceNumbersAreRawSequenceIndices");
            minSize = kv.FloatInput("m_flMinSize", 0f);
            maxSize = kv.FloatInput("m_flMaxSize", 5000f);
            startFadeSize = kv.FloatInput("m_flStartFadeSize", 100000000f);
            endFadeSize = kv.FloatInput("m_flEndFadeSize", 200000000f);
            distanceAlpha = kv.Bool("m_bDistanceAlpha");
            softEdges = kv.Bool("m_bSoftEdges");
            edgeSoftnessStart = kv.Float("m_flEdgeSoftnessStart", 0.6f);
            edgeSoftnessEnd = kv.Float("m_flEdgeSoftnessEnd", 0.5f);
            // shortcut: m_bParticleShadows / m_flShadowDensity (sprites shaded by particles between them and the light) are not drawn, as in VRF.
            kv.Ignore("m_bParticleShadows", "VRF does not draw particle self-shadowing");
            kv.Ignore("m_flShadowDensity", "VRF does not draw particle self-shadowing");
            outline = kv.Bool("m_bOutline");
            if (outline)
            {
                var c = kv.Color("m_OutlineColor", Vector3.One);
                outlineColor = new Vector4(SrgbToLinear(c.X), SrgbToLinear(c.Y), SrgbToLinear(c.Z), kv.Int("m_nOutlineAlpha", 255) / 255f);
                outlineRanges = new Vector4(kv.Float("m_flOutlineStart0", 0.5f), kv.Float("m_flOutlineEnd0", 0.7f),
                    kv.Float("m_flOutlineStart1", 0.6f), kv.Float("m_flOutlineEnd1", 0.8f));
            }
            else
            {
                foreach (var k in new[] { "m_OutlineColor", "m_nOutlineAlpha", "m_flOutlineStart0", "m_flOutlineEnd0", "m_flOutlineStart1", "m_flOutlineEnd1" })
                    kv.Ignore(k, "read only with m_bOutline");
            }
            if (!minSize.IsLiteral || !maxSize.IsLiteral || !startFadeSize.IsLiteral || !endFadeSize.IsLiteral)
                DynamicUniforms |= DynamicUniformFlags.SizeBounds;
            if (!CenterXOffset.IsLiteral || !CenterYOffset.IsLiteral)
                DynamicUniforms |= DynamicUniformFlags.CenterOffset;
            HasStaticUniforms = DynamicUniforms == DynamicUniformFlags.None;
        }

        static float SrgbToLinear(float c) => c > 0.04045f ? MathF.Pow((c + 0.055f) / 1.055f, 2.4f) : c / 12.92f;

        bool NormalAligned => Orientation is ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL
            or ParticleOrientation.PARTICLE_ORIENTATION_SCREENALIGN_TO_PARTICLE_NORMAL;

        static (Vector3, Vector3) QuadBasis(Vector3 baseRight, Vector3 baseUp, float roll, float yaw)
        {
            float c = MathF.Cos(roll), s = MathF.Sin(roll);
            var right = baseRight * c + baseUp * s;
            var up = baseUp * c - baseRight * s;
            if (yaw != 0f && up.LengthSquared() > 1e-12f)
                right = Vector3.Transform(right, Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(up), yaw));
            return (right, up);
        }

        static (Vector3, Vector3) Basis(ParticleOrientation o, in RenderView view, Vector3 normal, float roll, float yaw, float pitch)
        {
            switch (o)
            {
                case ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_ALIGNED:
                    return QuadBasis(view.Right, view.Up, roll, yaw);
                case ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_Z_ALIGNED:
                    return QuadBasis(Vector3.Cross(Vector3.UnitZ, view.Forward), Vector3.UnitZ, roll, yaw);
                case ParticleOrientation.PARTICLE_ORIENTATION_WORLD_Z_ALIGNED:
                    return QuadBasis(new Vector3(0f, -1f, 0f), Vector3.UnitX, roll, yaw);
                case ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL:
                {
                    var n = PMath.SafeNormalize(normal, Vector3.UnitZ, 1e-12f);
                    var reference = MathF.Abs(n.Z) > 0.1f ? new Vector3(0f, -1f, 0f) : Vector3.UnitZ;
                    var up = PMath.SafeNormalize(Vector3.Cross(n, reference), Vector3.UnitY, 1e-12f);
                    return QuadBasis(Vector3.Cross(up, n), up, roll, yaw);
                }
                case ParticleOrientation.PARTICLE_ORIENTATION_SCREENALIGN_TO_PARTICLE_NORMAL:
                {
                    if (normal.LengthSquared() < 1e-12f) return (view.Right, view.Up);
                    var n = Vector3.Normalize(normal);
                    var w = Vector3.Cross(n, view.Forward);
                    if (w.LengthSquared() < 1e-12f) return (view.Right, view.Up);
                    return QuadBasis(n, Vector3.Normalize(w), roll, yaw);
                }
                default:
                {
                    // VRF EulerAnglesToRotationMatrixRadians(pitch, yaw, roll): rows 0 and 1.
                    var m = Matrix4x4.CreateRotationX(roll) * Matrix4x4.CreateRotationY(pitch) * Matrix4x4.CreateRotationZ(yaw);
                    return (new Vector3(m.M11, m.M12, m.M13), new Vector3(m.M21, m.M22, m.M23));
                }
            }
        }

        /// <summary>VRF RenderSprites.UpdateVertices: one card per visible particle, in draw order.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<CardInstance> into)
        {
            into.Clear();
            FillAppend(s, ctx, into);
        }

        public void FillAppend(ParticleSystem s, RenderContext ctx, List<CardInstance> into)
        {
            var view = ctx.ViewCamera;
            bool screenSpace = ctx.ScreenSpaceView.HasValue;
            var scales = EvaluateScales(s, ctx, true);
            if (scales.Radius == 0f || scales.Alpha == 0f) return;
            var baseSheet = BaseSheet(ctx);
            int overrideSequence = OverrideSequence(sequenceOverride.Eval(s), baseSheet);
            bool zeroYaw = NormalAligned && !useYawWithNormalAligned;
            var extent = screenSpace && Orientation == ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_ALIGNED
                ? RenderView.ScreenAlignedExtentScale(view.WindowSize) : Vector2.One;
            var b = s.Particles;
            int count = b.Count;
            if (count == 0) return;
            int needed = into.Count + count;
            if (into.Capacity < needed)
            {
                int cap = Math.Max(into.Capacity, 64);
                while (cap < needed) cap *= 2;
                into.Capacity = cap;
            }
            bool sorted = SortsByDistance && count > 1;
            var order = sorted ? SortBackToFront(s, ctx.Camera.Location) : null;
            var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
            var normals = b.TryVectors(Field.Normal); var cNormal = b.ConstantVectors[(int)Field.Normal];
            var colors = b.TryVectors(Field.Color); var cColor = b.ConstantVectors[(int)Field.Color];
            var radii = b.TryFloats(Field.Radius); float cRadius = b.ConstantFloats[(int)Field.Radius];
            var alphas = b.TryFloats(Field.Alpha); float cAlpha = b.ConstantFloats[(int)Field.Alpha];
            var rolls = b.TryFloats(Field.Roll); float cRoll = b.ConstantFloats[(int)Field.Roll];
            var yaws = b.TryFloats(Field.Yaw); float cYaw = b.ConstantFloats[(int)Field.Yaw];
            var pitches = b.TryFloats(Field.Pitch); float cPitch = b.ConstantFloats[(int)Field.Pitch];
            var extra1 = b.TryFloats(Field.ShaderExtraData1); float cExtra1 = b.ConstantFloats[(int)Field.ShaderExtraData1];
            var extra2 = b.TryFloats(Field.ShaderExtraData2); float cExtra2 = b.ConstantFloats[(int)Field.ShaderExtraData2];
            var seq = b.TryFloats(Field.SequenceNumber); float cSeq = b.ConstantFloats[(int)Field.SequenceNumber];
            var seq2 = b.TryFloats(Field.SecondSequenceNumber); float cSeq2 = b.ConstantFloats[(int)Field.SecondSequenceNumber];
            var created = b.TryFloats(Field.CreationTime); float cCreated = b.ConstantFloats[(int)Field.CreationTime];
            var life = AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_FIT_LIFETIME ? b.TryFloats(Field.LifeDuration) : null;
            float cLife = b.ConstantFloats[(int)Field.LifeDuration];
            var manualFrame = AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES ? b.TryFloats(Field.ManualAnimationFrame) : null;
            float cManual = b.ConstantFloats[(int)Field.ManualAnimationFrame];
            var ids = b.TryFloats(Field.ParticleId); float cId = b.ConstantFloats[(int)Field.ParticleId];
            bool hasAlpha2 = Alpha2Field != Field.NoneDisabled && (int)Alpha2Field >= 0 && Fields.IsScalar(Alpha2Field);
            var alpha2Arr = hasAlpha2 ? b.TryFloats(Alpha2Field) : null;
            float cAlpha2 = hasAlpha2 ? b.ConstantFloats[(int)Alpha2Field] : 1f;
            float sysAge = s.Age;
            bool screenAligned = Orientation == ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_ALIGNED;
            float vrX = view.Right.X, vrY = view.Right.Y, vrZ = view.Right.Z;
            float vuX = view.Up.X, vuY = view.Up.Y, vuZ = view.Up.Z;
            float exX = extent.X, exY = extent.Y;
            float camBias = CameraBias;
            float camX = view.Location.X, camY = view.Location.Y, camZ = view.Location.Z;
            var constSequences = overrideSequence >= 0 ? new Vector2(overrideSequence)
                : seq == null && seq2 == null ? new Vector2(SequenceLane(cSeq, sequenceNumbersAreRawIndices, baseSheet), SequenceLane(cSeq2, sequenceNumbersAreRawIndices, baseSheet))
                : default;
            bool useConstSeq = overrideSequence >= 0 || (seq == null && seq2 == null);
            // shortcut: drawn at the step's end; VRF blends back when m_flMinimumTimeStep overshoots, and no effect here sets it.
            for (int n = 0; n < count; n++)
            {
                int i = sorted ? order[n] : count - 1 - n;
                var color = BlendColor(colors != null ? colors[i] : cColor, alphas != null ? alphas[i] : cAlpha, alpha2Arr != null ? alpha2Arr[i] : cAlpha2, scales);
                if (color.W < 1f / 255f) continue;
                float roll = (rolls != null ? rolls[i] : cRoll) * scales.Roll;
                float yaw = zeroYaw ? 0f : (yaws != null ? yaws[i] : cYaw);
                float pitch = pitches != null ? pitches[i] : cPitch;
                var normal = normals != null ? normals[i] : cNormal;
                Vector3 axisU, axisV;
                if (screenAligned && yaw == 0f)
                {
                    if (roll == 0f)
                    {
                        axisU = new Vector3(vrX * exX, vrY * exX, vrZ * exX);
                        axisV = new Vector3(vuX * exY, vuY * exY, vuZ * exY);
                    }
                    else
                    {
                        float cs = MathF.Cos(roll), sn = MathF.Sin(roll);
                        axisU = new Vector3((vrX * cs + vuX * sn) * exX, (vrY * cs + vuY * sn) * exX, (vrZ * cs + vuZ * sn) * exX);
                        axisV = new Vector3((vuX * cs - vrX * sn) * exY, (vuY * cs - vrY * sn) * exY, (vuZ * cs - vrZ * sn) * exY);
                    }
                }
                else
                {
                    var (right, up) = Basis(Orientation, view, normal, roll, yaw, pitch);
                    axisU = new Vector3(right.X * exX, right.Y * exX, right.Z * exX);
                    axisV = new Vector3(up.X * exY, up.Y * exY, up.Z * exY);
                }
                var sequences = useConstSeq ? constSequences
                    : new Vector2(SequenceLane(seq != null ? seq[i] : cSeq, sequenceNumbersAreRawIndices, baseSheet),
                        SequenceLane(seq2 != null ? seq2[i] : cSeq2, sequenceNumbersAreRawIndices, baseSheet));
                var p = pos != null ? pos[i] : cPos;
                if (camBias != 0f)
                {
                    float dx = camX - p.X, dy = camY - p.Y, dz = camZ - p.Z;
                    float l2 = dx * dx + dy * dy + dz * dz;
                    if (l2 > 0f) { float inv = camBias / MathF.Sqrt(l2); p = new Vector3(p.X + dx * inv, p.Y + dy * inv, p.Z + dz * inv); }
                }
                float pAge = sysAge - (created != null ? created[i] : cCreated);
                float sheetAge;
                if (AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_FIT_LIFETIME)
                {
                    float l = life != null ? life[i] : cLife;
                    sheetAge = l > 0f ? pAge / l : 0f;
                }
                else if (AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES)
                    sheetAge = manualFrame != null ? manualFrame[i] : cManual;
                else sheetAge = pAge;
                int pid = (int)(ids != null ? ids[i] : cId);
                into.Add(new CardInstance
                {
                    Position = p,
                    AxisU = axisU,
                    AxisV = axisV,
                    Color = color,
                    SheetInputs = new Vector4(s.Random.ForParticle(pid, 235), extra1 != null ? extra1[i] : cExtra1, sheetAge, extra2 != null ? extra2[i] : cExtra2),
                    Sequences = sequences,
                    RotationRadius = new Vector4(roll, yaw, pitch, (radii != null ? radii[i] : cRadius) * scales.Radius),
                    FacingAxis = normal,
                });
            }
        }

        protected override void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            SizeClampAndFade(u, !ctx.ScreenSpaceView.HasValue, minSize.Eval(s), startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize.Eval(s));
            ViewAngleFade(u, NormalAligned && FadesByViewAngle);
            u.uCenterOffset = new Vector2(CenterXOffset.Eval(s), CenterYOffset.Eval(s));
            u.uOutline = outline;
            u.uOutlineColor = outlineColor;
            u.uOutlineRanges = outlineRanges;
            u.uEdgeSoftness = distanceAlpha && softEdges ? new Vector2(edgeSoftnessEnd, edgeSoftnessStart) : new Vector2(1000f, -1000f);
        }

        protected override void DrawDynamicUniforms(ParticleSystem s, SpritecardUniforms u, DynamicUniformFlags flags)
        {
            if ((flags & DynamicUniformFlags.SizeBounds) != 0)
                u.uSizeBounds = new Vector4(minSize.Eval(s), startFadeSize.Eval(s), endFadeSize.Eval(s), maxSize.Eval(s));
            if ((flags & DynamicUniformFlags.CenterOffset) != 0)
                u.uCenterOffset = new Vector2(CenterXOffset.Eval(s), CenterYOffset.Eval(s));
        }
    }
}
