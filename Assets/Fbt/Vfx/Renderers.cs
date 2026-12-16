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
        /// <summary>Optional cap on rope subdivisions per segment (0 = unlimited, used for heavy-burst LOD).</summary>
        public int MaxRopeSubdivisions;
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
                ref readonly var point = ref s.ControlPointRef(controlPoint);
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

    /// <summary>VRF ParticleFunctionRenderer: the scales, colour blend, alpha 2, visibility and sort every renderer shares.</summary>
    public abstract class FunctionRenderer : Renderer
    {
        public readonly FloatInput RadiusScale, AlphaScale, RollScale;
        public readonly VectorInput ColorScale;
        public readonly ParticleColorBlendType ColorBlendType;
        public readonly Field Alpha2Field;
        readonly VisibilityInputs visibility;
        protected readonly int HsvShiftControlPoint;
        readonly ParticleSortingChoiceList sortMethod;
        public readonly bool OnlyRenderInEffectsWaterPass, OnlyRenderInEffectsBloomPass;
        /// <summary>Whether particles are sorted by camera distance at all (the system's m_bShouldSort).</summary>
        internal bool SystemSorts = true;

        protected FunctionRenderer(Kv kv) : base(kv)
        {
            OnlyRenderInEffectsWaterPass = kv.Bool("m_bOnlyRenderInEffectsWaterPass");
            OnlyRenderInEffectsBloomPass = kv.Bool("m_bOnlyRenderInEffectsBloomPass");
            RadiusScale = kv.FloatInput("m_flRadiusScale", 1f);
            AlphaScale = kv.FloatInput("m_flAlphaScale", 1f);
            RollScale = kv.FloatInput("m_flRollScale", 1f);
            ColorScale = kv.VectorInput("m_vecColorScale", Vector3.One);
            ColorBlendType = kv.Enum("m_nColorBlendType", ParticleColorBlendType.PARTICLE_COLOR_BLEND_MULTIPLY);
            Alpha2Field = kv.Field("m_nAlpha2Field", Field.AlphaAlternate);
            visibility = kv.SubOrNull("VisibilityInputs") is Kv vis ? new VisibilityInputs(vis) : new VisibilityInputs();
            sortMethod = kv.Enum("m_nSortMethod", ParticleSortingChoiceList.PARTICLE_SORTING_NEAREST);
            HsvShiftControlPoint = kv.Int("m_nHSVShiftControlPoint", -1);
        }

        /// <summary>Called once the initializers have run over particles [first, Count) (VRF InitializeParticles).</summary>
        public virtual void InitializeParticles(ParticleSystem s, int first) { }

        protected readonly struct Scales
        {
            public readonly float Radius, Alpha, Roll, VisibleAlpha;
            public readonly Vector4 Color;
            public Scales(float radius, float alpha, float roll, Vector4 color, float visibleAlpha)
            { Radius = radius; Alpha = alpha; Roll = roll; Color = color; VisibleAlpha = visibleAlpha; }
        }

        protected Scales EvaluateScales(ParticleSystem s, RenderContext ctx, bool withVisibility)
        {
            float alpha = AlphaScale.Eval(s) * ctx.EffectAlpha;
            float radius = RadiusScale.Eval(s), roll = RollScale.Eval(s);
            var color = new Vector4(ColorBlend.ConvertScale(ColorBlendType, ColorScale.Eval(s)), alpha);
            if (!withVisibility) return new Scales(radius, alpha, roll, color, 1f);
            var (visibleAlpha, visibleRadius) = visibility.Evaluate(s, ctx.Camera);
            return new Scales(radius * visibleRadius, alpha, roll, color, visibleAlpha);
        }

        /// <summary>Whether the visibility inputs scale by a control point or by the field of view.</summary>
        protected bool VisibilityScalesWithView => visibility.ScalesWithView;

        protected float CameraBias => visibility.CameraBias;

        protected Vector3 BiasTowardCamera(Vector3 position, Vector3 camera) =>
            CameraBias == 0f ? position : position + PMath.SafeNormalize(camera - position, Vector3.Zero, 0f) * CameraBias;

        protected float Alpha2(ParticleSystem s, int i)
        {
            if (Alpha2Field == Field.NoneDisabled || (int)Alpha2Field < 0 || !Fields.IsScalar(Alpha2Field)) return 1f;
            var arr = s.Particles.TryFloats(Alpha2Field);
            return arr != null ? arr[i] : s.Particles.ConstantFloats[(int)Alpha2Field];
        }

        protected Vector4 BlendColor(Vector3 color, float alpha, float alpha2, in Scales scales, float alphaPrescale = 1f)
        {
            if (ColorBlendType == ParticleColorBlendType.PARTICLE_COLOR_BLEND_MULTIPLY)
            {
                float r = color.X <= 0f ? 0f : color.X >= 1f ? scales.Color.X : color.X * scales.Color.X;
                float g = color.Y <= 0f ? 0f : color.Y >= 1f ? scales.Color.Y : color.Y * scales.Color.Y;
                float b = color.Z <= 0f ? 0f : color.Z >= 1f ? scales.Color.Z : color.Z * scales.Color.Z;
                float a = alphaPrescale * alpha * alpha2 * scales.VisibleAlpha;
                a = a <= 0f ? 0f : a >= 1f ? scales.Color.W : a * scales.Color.W;
                return new Vector4(r <= 0f ? 0f : r >= 1f ? 1f : r, g <= 0f ? 0f : g >= 1f ? 1f : g, b <= 0f ? 0f : b >= 1f ? 1f : b, a <= 0f ? 0f : a >= 1f ? 1f : a);
            }
            return ColorBlend.Apply(ColorBlendType, ColorBlend.ToBytes(color, alphaPrescale * alpha * alpha2 * scales.VisibleAlpha), scales.Color) / 255f;
        }

        protected virtual bool SortsByDistance => SystemSorts && sortMethod == ParticleSortingChoiceList.PARTICLE_SORTING_NEAREST;

        [ThreadStatic] static ulong[] sortKeys;
        [ThreadStatic] static int[] sortOrder;

        /// <summary>Particle indices, farthest from the camera first, ties by index (VRF SortBackToFront).</summary>
        protected static int[] SortBackToFront(ParticleSystem s, Vector3 camera)
        {
            var b = s.Particles;
            int count = b.Count;
            var pos = b.TryVectors(Field.Position);
            if (sortKeys == null || sortKeys.Length < count)
            {
                int cap = Math.Max(count, 64);
                sortKeys = new ulong[cap];
                sortOrder = new int[cap];
            }
            var keys = sortKeys;
            var order = sortOrder;
            if (pos == null)
            {
                for (int i = 0; i < count; i++) order[i] = i;
                return order;
            }
            float cx = camera.X, cy = camera.Y, cz = camera.Z;
            for (int i = 0; i < count; i++)
            {
                float dx = pos[i].X - cx, dy = pos[i].Y - cy, dz = pos[i].Z - cz;
                float d = dx * dx + dy * dy + dz * dz;
                keys[i] = ((ulong)~(uint)BitConverter.SingleToInt32Bits(d) << 32) | (uint)i;
            }
            Array.Sort(keys, 0, count);
            for (int i = 0; i < count; i++) order[i] = (int)(uint)keys[i];
            return order;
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

        public RenderSprites(Kv kv, int behaviorVersion)
            : base(kv, "materials/particle/base_sprite.vtex", kv.Bool("m_bOutline") || (kv.Bool("m_bDistanceAlpha") && kv.Bool("m_bSoftEdges")))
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

        static (Vector3 right, Vector3 up) NormalAlignedBase(Vector3 normal)
        {
            var n = PMath.SafeNormalize(normal, Vector3.UnitZ, 1e-12f);
            var reference = MathF.Abs(n.Z) > 0.1f ? new Vector3(0f, -1f, 0f) : Vector3.UnitZ;
            var up = PMath.SafeNormalize(Vector3.Cross(n, reference), Vector3.UnitY, 1e-12f);
            return (Vector3.Cross(up, n), up);
        }

        static (Vector3, Vector3) QuadBasis(Vector3 baseRight, Vector3 baseUp, float roll, float yaw)
        {
            Vector3 right, up;
            if (roll == 0f)
            {
                right = baseRight;
                up = baseUp;
            }
            else
            {
                float c = MathF.Cos(roll), s = MathF.Sin(roll);
                right = baseRight * c + baseUp * s;
                up = baseUp * c - baseRight * s;
            }
            if (yaw != 0f && up.LengthSquared() > 1e-12f)
            {
                float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw);
                var u = Vector3.Normalize(up);
                right = right * cy + Vector3.Cross(u, right) * sy + u * (Vector3.Dot(u, right) * (1f - cy));
            }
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
                    var (baseRight, up) = NormalAlignedBase(normal);
                    return QuadBasis(baseRight, up, roll, yaw);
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

        [ThreadStatic] static CardInstance[] cardScratch;

        static void GrowArrayPreserve<T>(ref T[] arr, int needed)
        {
            if (arr != null && arr.Length >= needed) return;
            int cap = arr == null || arr.Length == 0 ? 64 : arr.Length * 2;
            while (cap < needed) cap *= 2;
            Array.Resize(ref arr, cap);
        }

        /// <summary>VRF RenderSprites.UpdateVertices: one card per visible particle, in draw order.</summary>
        public void Fill(ParticleSystem s, RenderContext ctx, List<CardInstance> into)
        {
            into.Clear();
            FillAppend(s, ctx, into);
        }

        public void FillAppend(ParticleSystem s, RenderContext ctx, List<CardInstance> into)
        {
            int n = 0;
            FillRaw(s, ctx, ref cardScratch, ref n);
            if (n == 0) return;
            int needed = into.Count + n;
            if (into.Capacity < needed)
            {
                int cap = Math.Max(into.Capacity, 64);
                while (cap < needed) cap *= 2;
                into.Capacity = cap;
            }
            for (int i = 0; i < n; i++) into.Add(cardScratch[i]);
        }

        public void FillRaw(ParticleSystem s, RenderContext ctx, ref CardInstance[] items, ref int outCount)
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
            GrowArrayPreserve(ref items, outCount + count);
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
            bool anyLaterLayerSheet = false;
            for (int l = 1; l < Layers.Length; l++) if (Layers[l].HasSheet(ctx)) { anyLaterLayerSheet = true; break; }
            var seq2 = anyLaterLayerSheet ? b.TryFloats(Field.SecondSequenceNumber) : null;
            float cSeq2 = anyLaterLayerSheet ? b.ConstantFloats[(int)Field.SecondSequenceNumber] : 0f;
            var created = b.TryFloats(Field.CreationTime); float cCreated = b.ConstantFloats[(int)Field.CreationTime];
            var life = AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_FIT_LIFETIME ? b.TryFloats(Field.LifeDuration) : null;
            float cLife = b.ConstantFloats[(int)Field.LifeDuration];
            var manualFrame = AgeAnimationType == ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES ? b.TryFloats(Field.ManualAnimationFrame) : null;
            float cManual = b.ConstantFloats[(int)Field.ManualAnimationFrame];
            bool needsRandom = NeedsParticleRandom;
            var ids = needsRandom ? b.TryFloats(Field.ParticleId) : null; float cId = b.ConstantFloats[(int)Field.ParticleId];
            bool hasAlpha2 = Alpha2Field != Field.NoneDisabled && (int)Alpha2Field >= 0 && Fields.IsScalar(Alpha2Field);
            var alpha2Arr = hasAlpha2 ? b.TryFloats(Alpha2Field) : null;
            float cAlpha2 = hasAlpha2 ? b.ConstantFloats[(int)Alpha2Field] : 1f;
            bool cullZeroRadius = screenSpace || minSize.Eval(s) <= 0f;
            float sysAge = s.Age;
            bool constQuadBasis = false;
            float brX = 0f, brY = 0f, brZ = 0f, buX = 0f, buY = 0f, buZ = 0f;
            switch (Orientation)
            {
                case ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_ALIGNED:
                    constQuadBasis = true;
                    brX = view.Right.X; brY = view.Right.Y; brZ = view.Right.Z;
                    buX = view.Up.X; buY = view.Up.Y; buZ = view.Up.Z;
                    break;
                case ParticleOrientation.PARTICLE_ORIENTATION_SCREEN_Z_ALIGNED:
                {
                    constQuadBasis = true;
                    var r = Vector3.Cross(Vector3.UnitZ, view.Forward);
                    brX = r.X; brY = r.Y; brZ = r.Z;
                    buZ = 1f;
                    break;
                }
                case ParticleOrientation.PARTICLE_ORIENTATION_WORLD_Z_ALIGNED:
                    constQuadBasis = true;
                    brY = -1f;
                    buX = 1f;
                    break;
                case ParticleOrientation.PARTICLE_ORIENTATION_ALIGN_TO_PARTICLE_NORMAL:
                    if (normals == null)
                    {
                        constQuadBasis = true;
                        var (r, u) = NormalAlignedBase(cNormal);
                        brX = r.X; brY = r.Y; brZ = r.Z;
                        buX = u.X; buY = u.Y; buZ = u.Z;
                    }
                    break;
            }
            float exX = extent.X, exY = extent.Y;
            float brExX = brX * exX, brExY = brY * exX, brExZ = brZ * exX;
            float buExX = buX * exY, buExY = buY * exY, buExZ = buZ * exY;
            bool noYaw = zeroYaw || (yaws == null && cYaw == 0f);
            bool constAxisOnly = constQuadBasis && noYaw && rolls == null && cRoll == 0f;
            var constAxisU = new Vector3(brExX, brExY, brExZ);
            var constAxisV = new Vector3(buExX, buExY, buExZ);
            float camBias = CameraBias;
            float camX = view.Location.X, camY = view.Location.Y, camZ = view.Location.Z;
            var constSequences = overrideSequence >= 0 ? new Vector2(overrideSequence)
                : seq == null && seq2 == null
                    ? new Vector2(SequenceLane(cSeq, sequenceNumbersAreRawIndices, baseSheet), anyLaterLayerSheet ? SequenceLane(cSeq2, sequenceNumbersAreRawIndices, baseSheet) : 0f)
                : default;
            bool useConstSeq = overrideSequence >= 0 || (seq == null && seq2 == null);
            bool simpleMultiply = ColorBlendType == ParticleColorBlendType.PARTICLE_COLOR_BLEND_MULTIPLY;
            float scR = scales.Color.X, scG = scales.Color.Y, scB = scales.Color.Z, scA = scales.Color.W, visA = scales.VisibleAlpha;
            float radScale = scales.Radius, rollScale = scales.Roll;
            var ageAnimType = AgeAnimationType;
            // shortcut: drawn at the step's end; VRF blends back when m_flMinimumTimeStep overshoots, and no effect here sets it.
            for (int n = 0; n < count; n++)
            {
                int i = sorted ? order[n] : count - 1 - n;
                Vector4 color;
                if (simpleMultiply)
                {
                    float a = (alphas != null ? alphas[i] : cAlpha) * (alpha2Arr != null ? alpha2Arr[i] : cAlpha2) * visA;
                    a = a <= 0f ? 0f : a >= 1f ? scA : a * scA;
                    if (a < 1f / 255f) continue;
                    var col = colors != null ? colors[i] : cColor;
                    float r = col.X <= 0f ? 0f : col.X >= 1f ? scR : col.X * scR;
                    float g = col.Y <= 0f ? 0f : col.Y >= 1f ? scG : col.Y * scG;
                    float bl = col.Z <= 0f ? 0f : col.Z >= 1f ? scB : col.Z * scB;
                    color = new Vector4(r <= 0f ? 0f : r >= 1f ? 1f : r, g <= 0f ? 0f : g >= 1f ? 1f : g, bl <= 0f ? 0f : bl >= 1f ? 1f : bl, a >= 1f ? 1f : a);
                }
                else
                {
                    color = BlendColor(colors != null ? colors[i] : cColor, alphas != null ? alphas[i] : cAlpha, alpha2Arr != null ? alpha2Arr[i] : cAlpha2, scales);
                    if (color.W < 1f / 255f) continue;
                }
                float finalRadius = (radii != null ? radii[i] : cRadius) * radScale;
                if (cullZeroRadius && finalRadius <= 0f) continue;
                float roll = (rolls != null ? rolls[i] : cRoll) * rollScale;
                float yaw = noYaw ? 0f : (yaws != null ? yaws[i] : cYaw);
                float pitch = pitches != null ? pitches[i] : cPitch;
                var normal = normals != null ? normals[i] : cNormal;
                Vector3 axisU, axisV;
                if (constAxisOnly)
                {
                    axisU = constAxisU;
                    axisV = constAxisV;
                }
                else if (constQuadBasis && yaw == 0f)
                {
                    if (roll == 0f)
                    {
                        axisU = constAxisU;
                        axisV = constAxisV;
                    }
                    else
                    {
                        float cs = MathF.Cos(roll), sn = MathF.Sin(roll);
                        axisU = new Vector3((brX * cs + buX * sn) * exX, (brY * cs + buY * sn) * exX, (brZ * cs + buZ * sn) * exX);
                        axisV = new Vector3((buX * cs - brX * sn) * exY, (buY * cs - brY * sn) * exY, (buZ * cs - brZ * sn) * exY);
                    }
                }
                else if (constQuadBasis)
                {
                    var (right, up) = QuadBasis(new Vector3(brX, brY, brZ), new Vector3(buX, buY, buZ), roll, yaw);
                    axisU = new Vector3(right.X * exX, right.Y * exX, right.Z * exX);
                    axisV = new Vector3(up.X * exY, up.Y * exY, up.Z * exY);
                }
                else
                {
                    var (right, up) = Basis(Orientation, view, normal, roll, yaw, pitch);
                    axisU = new Vector3(right.X * exX, right.Y * exX, right.Z * exX);
                    axisV = new Vector3(up.X * exY, up.Y * exY, up.Z * exY);
                }
                var sequences = useConstSeq ? constSequences
                    : new Vector2(SequenceLane(seq != null ? seq[i] : cSeq, sequenceNumbersAreRawIndices, baseSheet),
                        anyLaterLayerSheet ? SequenceLane(seq2 != null ? seq2[i] : cSeq2, sequenceNumbersAreRawIndices, baseSheet) : 0f);
                var p = pos != null ? pos[i] : cPos;
                if (camBias != 0f)
                {
                    float dx = camX - p.X, dy = camY - p.Y, dz = camZ - p.Z;
                    float l2 = dx * dx + dy * dy + dz * dz;
                    if (l2 > 0f) { float inv = camBias / MathF.Sqrt(l2); p = new Vector3(p.X + dx * inv, p.Y + dy * inv, p.Z + dz * inv); }
                }
                float pAge = sysAge - (created != null ? created[i] : cCreated);
                float sheetAge;
                if (ageAnimType == ParticleAnimationType.ANIMATION_TYPE_FIT_LIFETIME)
                {
                    float l = life != null ? life[i] : cLife;
                    sheetAge = l > 0f ? pAge / l : 0f;
                }
                else if (ageAnimType == ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES)
                    sheetAge = manualFrame != null ? manualFrame[i] : cManual;
                else sheetAge = pAge;
                float pRand = needsRandom ? s.Random.ForParticle((int)(ids != null ? ids[i] : cId), 235) : 0f;
                ref var dst = ref items[outCount++];
                dst.Position = p;
                dst.AxisU = axisU;
                dst.AxisV = axisV;
                dst.Color = color;
                dst.SheetInputs = new Vector4(pRand, extra1 != null ? extra1[i] : cExtra1, sheetAge, extra2 != null ? extra2[i] : cExtra2);
                dst.Sequences = sequences;
                dst.RotationRadius = new Vector4(roll, yaw, pitch, finalRadius);
                dst.FacingAxis = normal;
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
