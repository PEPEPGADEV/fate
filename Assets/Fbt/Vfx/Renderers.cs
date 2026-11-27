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
                if (inputMin != inputMax) visibility = Functions.RemapClamped(proxyRadius, inputMin, inputMax, 0f, 1f);
                if (dotInputMin != dotInputMax)
                {
                    var from = dotCameraAngles ? camera.Forward : SpriteCard.SafeNormalize(toPoint);
                    var to = dotControlPointAngles ? point.Forward : SpriteCard.SafeNormalize(-toPoint);
                    visibility *= Functions.RemapClamped(Vector3.Dot(from, to), dotInputMin, dotInputMax, 0f, 1f);
                }
                if (distanceInputMin != distanceInputMax)
                    visibility *= Functions.RemapClamped(toPoint.Length(), distanceInputMin, distanceInputMax, 0f, 1f);
            }
            return (Functions.Lerp(alphaScaleMin, alphaScaleMax, visibility), Functions.Lerp(radiusScaleMin, radiusScaleMax, visibility));
        }
    }

    /// <summary>One entry of m_vecTexturesInput (VRF ParticleTextureLayer): a texture and how it folds into the layers below.</summary>
    public sealed class TextureLayer
    {
        public const int MaxLayers = 5;

        /// <summary>The texture path, or null for a gradient layer.</summary>
        public string Texture;
        /// <summary>A gradient layer's 64-texel ramp as sRGB bytes (VRF GenerateGradientTexture), else null.</summary>
        public byte[] Gradient;
        /// <summary>Whether the texture is decoded from sRGB; otherwise it is read as stored.</summary>
        public bool SrgbRead = true;
        public SpriteCardTextureChannel Channels = SpriteCardTextureChannel.SPRITECARD_TEXTURE_CHANNEL_MIX_RGBA;
        public SpriteCardTextureType EffectMode;
        public ParticleTextureLayerBlendType BlendMode;
        public FloatInput Blend = One, ScaleU = One, ScaleV = One, OffsetU = Zero, OffsetV = Zero, Distortion = Zero, ZoomScale = Zero, Rotation = Zero;
        public bool ClampUVs, RandomizeOffsets;
        public SpriteCardPerParticleScale PerParticleScale, PerParticleOffsetU, PerParticleOffsetV, PerParticleRotation,
            PerParticleZoom, PerParticleDistortion, PerParticleBlend;

        static readonly FloatInput One = FloatInput.Literal(1f), Zero = FloatInput.Literal(0f);

        public const int GradientWidth = 64;

        /// <summary>VRF ParticleTextureLayer.Build: the colour layers in composite order, the first being the base texture.</summary>
        public static TextureLayer[] Build(Kv kv, string defaultTexture, bool srgbRead, bool baseSrgbRead)
        {
            var parsed = new List<TextureLayer>();
            bool motionVectorsSeen = false;
            foreach (var o in kv.List("m_vecTexturesInput"))
            {
                var input = new Kv(o as Dictionary<string, object>);
                if (!input.Bool("m_bEnabled", true)) { IgnoreDisabled(input); continue; }
                var type = input.Enum("m_nTextureType", SpriteCardTextureType.SPRITECARD_TEXTURE_DIFFUSE);
                if (type == SpriteCardTextureType.SPRITECARD_TEXTURE_ANIMMOTIONVEC)
                {
                    // shortcut: motion vector sheets (warping the first two layers between frames) are not drawn; no effect here has one.
                    if (!motionVectorsSeen) input.Raw("m_hTexture");
                    motionVectorsSeen = true;
                    IgnoreDisabled(input);
                    continue;
                }
                if (type >= SpriteCardTextureType.SPRITECARD_TEXTURE_NORMALMAP || parsed.Count == MaxLayers) { IgnoreDisabled(input); continue; }

                var controlsKv = input.SubOrNull("m_TextureControls");
                var c = controlsKv ?? new Kv(null);
                bool has = controlsKv.HasValue;
                bool clamp = has && c.Bool("m_bClampUVs");
                bool zooms = type is SpriteCardTextureType.SPRITECARD_TEXTURE_ZOOM or SpriteCardTextureType.SPRITECARD_TEXTURE_UVDISTORTION_ZOOM;
                bool distorts = type is SpriteCardTextureType.SPRITECARD_TEXTURE_UVDISTORTION or SpriteCardTextureType.SPRITECARD_TEXTURE_UVDISTORTION_ZOOM;

                var layer = new TextureLayer();
                if (input.Bool("m_bReplaceTextureWithGradient"))
                {
                    layer.Gradient = GradientTexels(GradientStops(input));
                    input.Ignore("m_hTexture", "a gradient layer replaces its texture");
                }
                else
                {
                    if (!(input.Str("m_hTexture") is string name) || name.Length == 0) { IgnoreDisabled(input); continue; }
                    layer.Texture = name;
                    layer.SrgbRead = parsed.Count == 0 ? baseSrgbRead : srgbRead;
                    input.Ignore("m_Gradient", "only read when m_bReplaceTextureWithGradient");
                }
                layer.Channels = input.Enum("m_nTextureChannels", SpriteCardTextureChannel.SPRITECARD_TEXTURE_CHANNEL_MIX_RGBA);
                layer.BlendMode = input.Enum("m_nTextureBlendMode", ParticleTextureLayerBlendType.SPRITECARD_TEXTURE_BLEND_MULTIPLY);
                layer.Blend = input.FloatInput("m_flTextureBlend", 1f);
                layer.EffectMode = type;
                if (has)
                {
                    layer.ScaleU = c.FloatInput("m_flFinalTextureScaleU", 1f);
                    layer.ScaleV = c.FloatInput("m_flFinalTextureScaleV", 1f);
                    layer.OffsetU = c.FloatInput("m_flFinalTextureOffsetU", 0f);
                    layer.OffsetV = c.FloatInput("m_flFinalTextureOffsetV", 0f);
                    layer.Rotation = c.FloatInput("m_flFinalTextureUVRotation", 0f);
                    layer.Distortion = c.FloatInput("m_flDistortion", 0f);
                    layer.ZoomScale = c.FloatInput("m_flZoomScale", 0f);
                    layer.ClampUVs = clamp;
                    layer.RandomizeOffsets = c.Bool("m_bRandomizeOffsets");
                    layer.PerParticleScale = c.Enum("m_nPerParticleScale", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
                    layer.PerParticleOffsetU = c.Enum("m_nPerParticleOffsetU", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
                    layer.PerParticleOffsetV = c.Enum("m_nPerParticleOffsetV", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
                    layer.PerParticleRotation = c.Enum("m_nPerParticleRotation", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
                    if (zooms) layer.PerParticleZoom = c.Enum("m_nPerParticleZoom", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
                    else c.Ignore("m_nPerParticleZoom", "only a zoom layer scales its zoom per particle");
                    if (distorts) layer.PerParticleDistortion = c.Enum("m_nPerParticleDistortion", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
                    else c.Ignore("m_nPerParticleDistortion", "only a distortion layer scales its distortion per particle");
                    layer.PerParticleBlend = c.Enum("m_nPerParticleBlend", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
                }
                input.Ignore("m_nTextureFilter", "texture filtering is the importer's (trilinear)");
                input.Ignore("m_nTextureRepeatMode", "VRF does not read it; repeat is decided by m_bClampUVs");
                input.Ignore("m_bSamplerWrap", "VRF does not read it; repeat is decided by m_bClampUVs");
                parsed.Add(layer);
            }
            if (parsed.Count == 0) parsed.Add(new TextureLayer { Texture = defaultTexture, SrgbRead = baseSrgbRead });
            return parsed.ToArray();
        }

        static void IgnoreDisabled(Kv input)
        {
            foreach (var key in new List<string>(input.Data.Keys)) input.Ignore(key, "the layer is disabled or is not a colour layer");
        }

        /// <summary>m_Gradient.m_Stops as (position, byte colour), taken as stored.</summary>
        static List<(float position, Vector3 color)> GradientStops(Kv input)
        {
            var stops = new List<(float, Vector3)>();
            if (!(input.SubOrNull("m_Gradient") is Kv g)) return stops;
            foreach (var o in g.List("m_Stops"))
            {
                var stop = new Kv(o as Dictionary<string, object>);
                stops.Add((stop.Float("m_flPosition"), stop.Has("m_Color") ? stop.Vec("m_Color") : new Vector3(255f)));
            }
            return stops;
        }

        /// <summary>VRF MaterialLoader.GenerateGradientTexture: 64 opaque sRGB texels, texel x sampling x / 64.</summary>
        public static byte[] GradientTexels(List<(float position, Vector3 color)> input)
        {
            var stops = new (float position, byte r, byte g, byte b)[input.Count];
            for (int i = 0; i < input.Count; i++)
                stops[i] = (Math.Clamp(input[i].position, 0f, 1f), (byte)input[i].color.X, (byte)input[i].color.Y, (byte)input[i].color.Z);
            // Stable insertion sort, as VRF does for up to 32 stops (and keeps stable beyond).
            for (int i = 1; i < stops.Length; i++)
            {
                var stop = stops[i];
                int j = i - 1;
                while (j >= 0 && stops[j].position > stop.position) { stops[j + 1] = stops[j]; j--; }
                stops[j + 1] = stop;
            }
            var texels = new byte[GradientWidth * 4];
            for (int x = 0; x < GradientWidth; x++)
            {
                var (r, g, b) = Sample(stops, x / (float)GradientWidth);
                texels[x * 4] = r; texels[x * 4 + 1] = g; texels[x * 4 + 2] = b; texels[x * 4 + 3] = 255;
            }
            return texels;
        }

        static (byte, byte, byte) Sample((float position, byte r, byte g, byte b)[] stops, float position)
        {
            if (stops.Length == 0) return (255, 255, 255);
            int low = -1, first = 0, last = stops.Length - 1;
            while (first <= last)
            {
                int middle = (first + last) >> 1;
                float p = stops[middle].position;
                if (p == position) { low = middle; break; }
                if (p < position) { low = middle; first = middle + 1; }
                else last = middle - 1;
            }
            if (low == -1) return (stops[0].r, stops[0].g, stops[0].b);
            if (low == stops.Length - 1) return (stops[low].r, stops[low].g, stops[low].b);
            var lo = stops[low];
            var hi = stops[low + 1];
            float span = hi.position - lo.position;
            if (span < 1e-5f) return (lo.r, lo.g, lo.b);
            float f = (position - lo.position) / span;
            return (Ch(lo.r, hi.r, f), Ch(lo.g, hi.g, f), Ch(lo.b, hi.b, f));
            static byte Ch(byte a, byte b, float t) => (byte)(int)((b - a) * t + a);
        }

        Func<string, SpriteSheet> cachedSheetOf;
        SpriteSheet cachedSheet;
        /// <summary>Cached view-layer texture handle owned by VfxPlayer to avoid per-draw path lookups.</summary>
        public object ViewTexture;
        public bool ViewTextureResolved;

        public void ResolveSheet(Func<string, SpriteSheet> sheetOf)
        {
            if (Texture == null || ReferenceEquals(cachedSheetOf, sheetOf)) return;
            cachedSheet = sheetOf(Texture);
            cachedSheetOf = sheetOf;
        }

        public SpriteSheet Sheet(RenderContext ctx)
        {
            if (Texture == null) return null;
            var fn = ctx.SheetOf;
            if (ReferenceEquals(cachedSheetOf, fn)) return cachedSheet;
            var sheet = fn(Texture);
            cachedSheet = sheet;
            cachedSheetOf = fn;
            return sheet;
        }

        public bool HasSheet(RenderContext ctx) => Sheet(ctx) is SpriteSheet s && s.Sequences.Count > 0;

        internal bool HasStaticUniforms => Blend.IsLiteral && ScaleU.IsLiteral && ScaleV.IsLiteral
            && OffsetU.IsLiteral && OffsetV.IsLiteral && Distortion.IsLiteral && ZoomScale.IsLiteral && Rotation.IsLiteral;
    }

    /// <summary>The spritecard shader's uniforms for one draw, named as in VRF particle_spritecard.*.slang.</summary>
    public sealed class SpritecardUniforms
    {
        const int L = TextureLayer.MaxLayers;
        // Render state
        public ParticleBlendMode BlendMode;
        public bool DepthTest = true, ReverseDepthTest;
        /// <summary>m_bDrawAsOpaque (ropes): drawn without blending, writing depth.</summary>
        public bool Opaque;
        // Vertex stage
        public bool uGammaCorrectVertexColors = true;
        public float uDepthBias;
        public bool uSizeClampAndFade;
        public Vector4 uSizeBounds = new Vector4(0f, 1f, 2f, 1f);
        public bool uViewAngleFade;
        public Vector2 uViewAngleFadeDots = new Vector2(1f, 2f);
        public Vector2 uCenterOffset;
        public Vector2 uRopeVMapping = new Vector2(0f, 1f);
        public bool uClampV;
        public readonly Vector4[] uLayerUvScaleOffset = new Vector4[L];
        public readonly float[] uLayerUvRotation = new float[L];
        /// <summary>Per particle modes per layer: (scale, offset u, offset v, rotation) and (zoom, distortion, blend, randomize offsets).</summary>
        public readonly Vector4[] uLayerModesA = new Vector4[L], uLayerModesB = new Vector4[L];
        public readonly bool[] uLayerLookup = new bool[L];
        public bool uAnyLayerHasSheet;
        public int uAlphaReferenceMode, uAlphaRefWindowMode;
        public bool uAlphaReference;
        public readonly Vector2[] uLayerSheet = new Vector2[L];
        public Vector2 uFrameZoom = Vector2.One;
        public float uAnimationRate = 1f;
        public bool uAnimateInFps;
        public bool uCropFrames;
        public Vector3 uTrailHeadColorScale = Vector3.One, uTrailTailColorScale = Vector3.One;
        // Fragment stage
        public float uOverbrightFactor = 1f, uAddSelfAmount = 1f, uDiffuseAmount = 1f, uSelfIllumAmount, uDesaturation;
        public bool uBlendFrames = true, uMaxLuminanceFrameBlend;
        public int uLightingMode;
        public Vector3 uHsvShift = new Vector3(0f, 1f, 1f);
        public Vector2 uAlphaRemap = new Vector2(1f, 0f);
        public Vector2 uEdgeSoftness = new Vector2(1000f, -1000f);
        public bool uOutline;
        public Vector4 uOutlineColor = Vector4.One, uOutlineRanges = new Vector4(0.5f, 0.7f, 0.6f, 0.8f);
        public bool uFeathering;
        public Vector2 uFeatheringRange;
        public float uFeatheringFilter = 1f;
        public bool uFogParticles, uSaturateColor = true, uUnsignedBlendAlpha, uClampLayers;
        public Vector2 uAlphaReferenceOpaque, uAlphaReferenceSoftness;
        public bool uRefract;
        public float uRefractAmount = 1f;
        public int uRefractBlurRadius;
        public bool uRefractBlurBox, uRefractSolid;
        public int uLayerCount = 1;
        public readonly int[] uLayerChannels = new int[L], uLayerBlendMode = new int[L], uLayerEffectMode = new int[L];
        public readonly float[] uLayerBlend = new float[L], uLayerDistortion = new float[L], uLayerZoomScale = new float[L];
        /// <summary>Layers read as stored rather than decoded from sRGB (the view's textures are all imported sRGB).</summary>
        public readonly bool[] uLayerRaw = new bool[L];
        public readonly bool[] uLayerClamp = new bool[L];
    }

    /// <summary>
    /// VRF ParticleFunctionRenderer and ParticleSpritecardRenderer: the settings shared by sprites,
    /// trails and ropes. Each renderer fills its instance or vertex records as VRF UpdateVertices does
    /// and its uniforms as VRF Render does; the view uploads both and the spritecard shader (a port of
    /// particle_spritecard.vert/.frag.slang) expands and shades them.
    /// </summary>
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
            CameraBias == 0f ? position : position + SafeNormalize(camera - position) * CameraBias;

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

        protected bool SortsByDistance => SystemSorts && sortMethod == ParticleSortingChoiceList.PARTICLE_SORTING_NEAREST;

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
            float cx = camera.X, cy = camera.Y, cz = camera.Z;
            if (pos != null)
            {
                for (int i = 0; i < count; i++)
                {
                    float dx = pos[i].X - cx, dy = pos[i].Y - cy, dz = pos[i].Z - cz;
                    float d = dx * dx + dy * dy + dz * dz;
                    keys[i] = ((ulong)~(uint)BitConverter.SingleToInt32Bits(d) << 32) | (uint)i;
                }
            }
            else
            {
                var p = b.ConstantVectors[(int)Field.Position];
                float dx = p.X - cx, dy = p.Y - cy, dz = p.Z - cz;
                uint bits = ~(uint)BitConverter.SingleToInt32Bits(dx * dx + dy * dy + dz * dz);
                for (int i = 0; i < count; i++) keys[i] = ((ulong)bits << 32) | (uint)i;
            }
            Array.Sort(keys, 0, count);
            for (int i = 0; i < count; i++) order[i] = (int)(uint)keys[i];
            return order;
        }

        public static Vector3 SafeNormalize(Vector3 v)
        {
            float l = v.LengthSquared();
            return l == 0f ? Vector3.Zero : v / MathF.Sqrt(l);
        }

        public static Vector3 SafeNormalize(Vector3 v, Vector3 fallback, float minLengthSquared = 0f)
        {
            float l = v.LengthSquared();
            return l > minLengthSquared ? v / MathF.Sqrt(l) : fallback;
        }
    }

    public abstract class SpriteCard : FunctionRenderer
    {
        // ParticleSpritecardRenderer
        readonly ParticleLightingQuality lightingMode;
        readonly FloatInput overbright, diffuseAmount, selfIllumAmount, desaturation, alphaMapToZero, alphaMapToOne, addSelfAmount,
            centerXOffset, centerYOffset, depthBias, featheringMinDist, featheringMaxDist, featheringFilter, refractAmount,
            alphaReferenceSoftness, motionVectorScaleU, motionVectorScaleV;
        readonly bool gammaCorrectVertexColors, maxLuminanceFrameBlend, saturateColorPreAlphaBlend, unsignedBlendAlpha, clampLayers;
        readonly ParticleDepthFeatheringMode featheringMode;
        public readonly bool Refract;
        readonly int refractBlurRadius;
        readonly BlurFilterType refractBlurType;
        readonly bool refractSolid;
        public readonly bool DisableZBuffering, ReverseZBuffering, Fogged;
        readonly SpriteCardPerParticleScale perParticleAlphaReference, perParticleAlphaRefWindow;
        readonly ParticleAlphaReferenceType alphaReferenceType;
        public readonly ParticleBlendMode BlendMode;
        readonly bool blendFrames;
        readonly float animationRate;
        readonly ParticleAnimationType animationType;
        protected ParticleAnimationType AgeAnimationType;
        readonly bool animateInFps;
        readonly float startFadeDot, endFadeDot;
        readonly ParticleSequenceCropOverride cropOverride;
        public readonly TextureLayer[] Layers;
        /// <summary>True when Uniforms() produces identical values for every instance of this renderer.</summary>
        public bool HasStaticUniforms { get; protected set; }
        protected virtual bool IsOpaque => false;
        /// <summary>True when multiple instances of this renderer can merge into one draw call (commutative blend, static uniforms).</summary>
        public bool CanBatch => HasStaticUniforms && !Refract && !IsOpaque
            && (BlendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_ADD
                || BlendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN);

        protected SpriteCard(Kv kv, string defaultTexture) : base(kv)
        {
            lightingMode = kv.Enum("m_nLightingMode", ParticleLightingQuality.PARTICLE_LIGHTING_PER_PARTICLE);
            overbright = kv.FloatInput("m_flOverbrightFactor", 1f);
            addSelfAmount = kv.FloatInput("m_flAddSelfAmount", 0f);
            depthBias = kv.FloatInput("m_flDepthBias", 0f);
            diffuseAmount = kv.FloatInput("m_flDiffuseAmount", 1f);
            kv.Ignore("m_nLightingControlPoint", "moves where the scene light is sampled; particles here take a neutral light everywhere");
            selfIllumAmount = kv.FloatInput("m_flSelfIllumAmount", 0f);
            desaturation = kv.FloatInput("m_flDesaturation", 0f);
            alphaMapToZero = kv.FloatInput("m_flSourceAlphaValueToMapToZero", 0f);
            alphaMapToOne = kv.FloatInput("m_flSourceAlphaValueToMapToOne", 1f);
            gammaCorrectVertexColors = kv.Bool("m_bGammaCorrectVertexColors", true);
            maxLuminanceFrameBlend = kv.Bool("m_bMaxLuminanceBlendingSequence0");
            centerXOffset = kv.FloatInput("m_flCenterXOffset", 0f);
            centerYOffset = kv.FloatInput("m_flCenterYOffset", 0f);
            featheringMode = kv.Enum("m_nFeatheringMode", ParticleDepthFeatheringMode.PARTICLE_DEPTH_FEATHERING_OFF);
            featheringMinDist = kv.FloatInput("m_flFeatheringMinDist", 0f);
            featheringMaxDist = kv.FloatInput("m_flFeatheringMaxDist", 15f);
            featheringFilter = kv.FloatInput("m_flFeatheringFilter", 0f);
            Refract = kv.Bool("m_bRefract");
            refractAmount = kv.FloatInput("m_flRefractAmount", 1f);
            refractBlurRadius = Math.Clamp(kv.Int("m_nRefractBlurRadius"), 0, 4);
            refractBlurType = kv.Enum("m_nRefractBlurType", BlurFilterType.BLURFILTER_GAUSSIAN);
            refractSolid = kv.Bool("m_bRefractSolid");
            DisableZBuffering = kv.Bool("m_bDisableZBuffering");
            ReverseZBuffering = kv.Bool("m_bReverseZBuffering");
            perParticleAlphaReference = kv.Enum("m_nPerParticleAlphaReference", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
            perParticleAlphaRefWindow = kv.Enum("m_nPerParticleAlphaRefWindow", SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE);
            alphaReferenceType = kv.Enum("m_nAlphaReferenceType", ParticleAlphaReferenceType.PARTICLE_ALPHA_REFERENCE_ALPHA_ALPHA);
            alphaReferenceSoftness = kv.FloatInput("m_flAlphaReferenceSoftness", 0f);
            BlendMode = ReadBlendMode(kv);
            blendFrames = kv.Bool("m_bBlendFramesSeq0", true);
            animationRate = kv.Float("m_flAnimationRate", 0.1f);
            animationType = kv.Enum("m_nAnimationType", ParticleAnimationType.ANIMATION_TYPE_FIXED_RATE);
            AgeAnimationType = animationType;
            animateInFps = kv.Bool("m_bAnimateInFPS");
            startFadeDot = kv.Float("m_flStartFadeDot", 1f);
            endFadeDot = kv.Float("m_flEndFadeDot", 2f);
            motionVectorScaleU = kv.FloatInput("m_flMotionVectorScaleU", 1f);
            motionVectorScaleV = kv.FloatInput("m_flMotionVectorScaleV", 1f);
            saturateColorPreAlphaBlend = kv.Bool("m_bSaturateColorPreAlphaBlend", true);
            kv.Ignore("m_bUseMixedResolutionRendering", "VRF draws at full resolution too");
            kv.Ignore("m_bTintByFOW", "fog of war tint; this game has no fog of war");
            kv.Ignore("m_bTintByGlobalLight", "global light tint; particles here take a neutral light");
            kv.Ignore("m_flTintByFOWAlpha", "fog of war tint; this game has no fog of war");

            // Dota (VRF GameInfo): no particle keys in gameinfo.gi, so not fogged by default, static combo shaders
            // (no feature branching), and its shaders have texture layers: unsigned blend alpha, clamped layers.
            Fogged = kv.Enum("m_nFogType", ParticleFogType.PARTICLE_FOG_GAME_DEFAULT) == ParticleFogType.PARTICLE_FOG_ENABLED;
            unsignedBlendAlpha = true;
            clampLayers = true;
            bool texturesAreColor = !Refract;
            bool rawMod2xBase = BlendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_MOD2X;
            Layers = TextureLayer.Build(kv, defaultTexture, texturesAreColor, texturesAreColor && !rawMod2xBase);
            cropOverride = kv.Enum("m_nCropTextureOverride", ParticleSequenceCropOverride.PARTICLE_SEQUENCE_CROP_OVERRIDE_DEFAULT);
            bool staticUniforms = HsvShiftControlPoint < 0
                && overbright.IsLiteral && addSelfAmount.IsLiteral && diffuseAmount.IsLiteral
                && selfIllumAmount.IsLiteral && desaturation.IsLiteral && alphaMapToZero.IsLiteral
                && alphaMapToOne.IsLiteral && depthBias.IsLiteral
                && (!WantsSceneDepth || (featheringMinDist.IsLiteral && featheringMaxDist.IsLiteral))
                && featheringFilter.IsLiteral
                && (!Refract || refractAmount.IsLiteral)
                && (perParticleAlphaReference == SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE || alphaReferenceSoftness.IsLiteral);
            for (int l = 0; l < Layers.Length && staticUniforms; l++) staticUniforms &= Layers[l].HasStaticUniforms;
            HasStaticUniforms = staticUniforms;
        }

        /// <summary>m_nOutputBlendMode, or the older m_bAdditive / m_bMod2X flags it replaced.</summary>
        static ParticleBlendMode ReadBlendMode(Kv kv)
        {
            if (kv.Has("m_nOutputBlendMode")) return kv.Enum("m_nOutputBlendMode", ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_ALPHA);
            if (kv.Bool("m_bAdditive")) return ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_ADD;
            if (kv.Bool("m_bMod2X")) return ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_MOD2X;
            return ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_ALPHA;
        }

        protected FloatInput CenterXOffset => centerXOffset;
        protected FloatInput CenterYOffset => centerYOffset;

        public bool WantsSceneDepth => featheringMode != ParticleDepthFeatheringMode.PARTICLE_DEPTH_FEATHERING_OFF;
        public bool WantsSceneColor => Refract;

        /// <summary>
        /// Whether it draws this frame: VRF skips a renderer whose run strength is 0.
        /// </summary>
        // shortcut: water and bloom effects-pass renderers draw nowhere (this game has neither pass).
        public bool Draws(ParticleSystem s) =>
            s.Particles.Count > 0 && !OnlyRenderInEffectsWaterPass && !OnlyRenderInEffectsBloomPass && Strength(s) > 0f;

        /// <summary>VRF ReadParticleRandoms: a random value fixed for the particle's life.</summary>
        protected static float ParticleRandom(ParticleSystem s, int i) => s.Random.ForParticle(s.ParticleId(i), 235);

        protected float SheetAge(ParticleSystem s, int i) => AgeAnimationType switch
        {
            ParticleAnimationType.ANIMATION_TYPE_FIT_LIFETIME => s.Particles.Floats(Field.LifeDuration)[i] > 0f
                ? s.ParticleAge(i) / s.Particles.Floats(Field.LifeDuration)[i] : 0f,
            ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES => s.Particles.Floats(Field.ManualAnimationFrame)[i],
            _ => s.ParticleAge(i),
        };

        protected SpriteSheet BaseSheet(RenderContext ctx) => Layers[0].Sheet(ctx);

        /// <summary>VRF SequenceLane: rounded, then looked up as a sequence id of the first layer's sheet (unknown ids play 0).</summary>
        protected static float SequenceLane(float sequenceNumber, bool rawIndices, SpriteSheet sheet)
        {
            int number = (int)MathF.Round(sequenceNumber);
            if (rawIndices || sheet == null) return (short)number;
            return Math.Max(sheet.GetSequenceIndex(number), 0);
        }

        protected float SequenceLane(float sequenceNumber, bool rawIndices, RenderContext ctx) =>
            SequenceLane(sequenceNumber, rawIndices, BaseSheet(ctx));

        protected static int OverrideSequence(float sequenceOverride, SpriteSheet sheet)
        {
            int number = (int)sequenceOverride;
            if (number == -1 || sheet == null) return -1;
            return Math.Max(sheet.GetSequenceIndex(number), 0);
        }

        protected int OverrideSequence(float sequenceOverride, RenderContext ctx) =>
            OverrideSequence(sequenceOverride, BaseSheet(ctx));

        bool CropsFrames => cropOverride switch
        {
            ParticleSequenceCropOverride.PARTICLE_SEQUENCE_CROP_OVERRIDE_DEFAULT => LaterLayersAreColorLookups(),
            ParticleSequenceCropOverride.PARTICLE_SEQUENCE_CROP_OVERRIDE_FORCE_ON => true,
            _ => false,
        };

        bool LaterLayersAreColorLookups()
        {
            for (int l = 1; l < Layers.Length; l++)
                if (Layers[l].EffectMode != SpriteCardTextureType.SPRITECARD_TEXTURE_1D_COLOR_LOOKUP) return false;
            return true;
        }

        protected bool FadesByViewAngle => startFadeDot < 1f && endFadeDot > startFadeDot;

        protected void ViewAngleFade(SpritecardUniforms u, bool active)
        {
            u.uViewAngleFade = active;
            u.uViewAngleFadeDots = new Vector2(startFadeDot, endFadeDot);
        }

        protected static void SizeClampAndFade(SpritecardUniforms u, bool active, float min, float startFade, float endFade, float max)
        {
            u.uSizeClampAndFade = active;
            u.uSizeBounds = new Vector4(min, startFade, endFade, max);
        }

        /// <summary>VRF RibbonWidthAxis.</summary>
        protected static Vector3 RibbonWidthAxis(Vector3 direction, Vector3 planeNormal)
        {
            var w = Vector3.Cross(direction, planeNormal);
            if (w.LengthSquared() > 1e-12f) return Vector3.Normalize(w);
            var reference = MathF.Abs(direction.Z) < 0.999f ? Vector3.UnitZ : Vector3.UnitX;
            return SafeNormalize(Vector3.Cross(direction, reference), Vector3.UnitX);
        }

        static float Saturate(float x) => Math.Clamp(x, 0f, 1f);

        // ---------------- Uniforms (VRF Render, SetSharedUniforms, ParticleTextureLayer.Bind) ----------------

        /// <summary>Fills every uniform of this draw; call after the renderer's Fill for the same frame.</summary>
        public void Uniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            u.BlendMode = BlendMode;
            bool depthSettings = BlendMode != ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN;
            u.DepthTest = !(depthSettings && DisableZBuffering);
            u.ReverseDepthTest = depthSettings && !DisableZBuffering && ReverseZBuffering;
            BindLayers(s, ctx, u);
            SetShared(s, u);
            u.uBlendFrames = blendFrames;
            u.uCropFrames = CropsFrames;
            u.uAnimationRate = animationType == ParticleAnimationType.ANIMATION_TYPE_MANUAL_FRAMES ? 1f : animationRate;
            u.uAnimateInFps = animateInFps;
            u.uOutline = false;
            u.uEdgeSoftness = new Vector2(1000f, -1000f);
            u.Opaque = false;
            DrawUniforms(s, ctx, u);
        }

        /// <summary>VRF SetDrawUniforms: what only this renderer sets.</summary>
        protected abstract void DrawUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u);

        void BindLayers(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            u.uLayerCount = Layers.Length;
            var frameZoom = Vector2.One;
            bool anySheet = false;
            for (int l = 0; l < TextureLayer.MaxLayers; l++)
            {
                if (l >= Layers.Length)
                {
                    u.uLayerSheet[l] = Vector2.Zero;
                    u.uLayerUvScaleOffset[l] = new Vector4(1f, 1f, 0f, 0f);
                    continue;
                }
                var layer = Layers[l];
                float zoom = layer.ZoomScale.Eval(s);
                u.uLayerChannels[l] = (int)layer.Channels;
                u.uLayerBlendMode[l] = (int)layer.BlendMode;
                u.uLayerBlend[l] = layer.Blend.Eval(s);
                u.uLayerEffectMode[l] = (int)layer.EffectMode;
                u.uLayerDistortion[l] = layer.Distortion.Eval(s);
                u.uLayerZoomScale[l] = zoom - 10f * MathF.Floor(zoom / 10f);
                if (l == 0) frameZoom.X = Saturate(1f / zoom);
                else if (l == 1) frameZoom.Y = Saturate(1f / zoom);

                var sheet = layer.Sheet(ctx);
                var (firstRow, count) = ctx.Sheets.GetRows(sheet);
                bool hasSheet = count > 0;
                anySheet |= hasSheet;
                float rotation = layer.Rotation.Eval(s);
                u.uLayerUvScaleOffset[l] = new Vector4(layer.ScaleU.Eval(s), layer.ScaleV.Eval(s), layer.OffsetU.Eval(s), layer.OffsetV.Eval(s));
                u.uLayerUvRotation[l] = hasSheet ? rotation : rotation * MathF.PI / 180f;
                u.uLayerSheet[l] = new Vector2(firstRow, count);
                u.uLayerModesA[l] = new Vector4((int)layer.PerParticleScale, (int)layer.PerParticleOffsetU, (int)layer.PerParticleOffsetV, (int)layer.PerParticleRotation);
                u.uLayerModesB[l] = new Vector4((int)layer.PerParticleZoom, (int)layer.PerParticleDistortion, (int)layer.PerParticleBlend, layer.RandomizeOffsets ? 1f : 0f);
                u.uLayerLookup[l] = layer.EffectMode == SpriteCardTextureType.SPRITECARD_TEXTURE_1D_COLOR_LOOKUP;
                u.uLayerRaw[l] = layer.Gradient == null && !layer.SrgbRead;
                u.uLayerClamp[l] = layer.ClampUVs;
            }
            u.uFrameZoom = frameZoom;
            u.uAnyLayerHasSheet = anySheet;
            motionVectorScaleU.Eval(s); motionVectorScaleV.Eval(s); // read with the motion vectors, which are not drawn
        }

        void SetShared(ParticleSystem s, SpritecardUniforms u)
        {
            u.uOverbrightFactor = overbright.Eval(s);
            // A literal amount at or below zero turns add-self off.
            bool addSelfDisabled = addSelfAmount.IsLiteral && addSelfAmount.Eval(s) <= 0f;
            u.uAddSelfAmount = addSelfDisabled ? 1f : 1f + addSelfAmount.Eval(s);
            u.uDiffuseAmount = diffuseAmount.Eval(s);
            u.uSelfIllumAmount = selfIllumAmount.Eval(s);
            u.uDesaturation = Saturate(desaturation.Eval(s));
            u.uHsvShift = HsvShiftControlPoint >= 0 ? s.ControlPoint(HsvShiftControlPoint).Position + new Vector3(0f, 1f, 1f) : new Vector3(0f, 1f, 1f);
            float mapZero = alphaMapToZero.Eval(s), mapOne = alphaMapToOne.Eval(s);
            u.uAlphaRemap = new Vector2(1f / (mapOne - mapZero), -mapZero);
            u.uGammaCorrectVertexColors = gammaCorrectVertexColors;
            u.uDepthBias = -depthBias.Eval(s);
            u.uMaxLuminanceFrameBlend = maxLuminanceFrameBlend;
            u.uSaturateColor = saturateColorPreAlphaBlend;
            u.uUnsignedBlendAlpha = unsignedBlendAlpha;
            u.uClampLayers = clampLayers;
            u.uLightingMode = (int)lightingMode;
            u.uFeathering = WantsSceneDepth;
            if (WantsSceneDepth) u.uFeatheringRange = new Vector2(featheringMinDist.Eval(s), featheringMaxDist.Eval(s));
            u.uFeatheringFilter = featheringFilter.Eval(s);
            u.uFogParticles = Fogged;
            bool alphaTested = perParticleAlphaReference != SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE;
            u.uAlphaReference = alphaTested;
            u.uAlphaReferenceMode = (int)perParticleAlphaReference;
            u.uAlphaRefWindowMode = (int)perParticleAlphaRefWindow;
            if (alphaTested)
            {
                float softness = alphaReferenceSoftness.Eval(s);
                bool windowed = perParticleAlphaRefWindow != SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE;
                u.uAlphaReferenceOpaque = new Vector2(
                    alphaReferenceType is ParticleAlphaReferenceType.PARTICLE_ALPHA_REFERENCE_OPAQUE_ALPHA or ParticleAlphaReferenceType.PARTICLE_ALPHA_REFERENCE_OPAQUE_OPAQUE ? 1f : 0f,
                    alphaReferenceType is ParticleAlphaReferenceType.PARTICLE_ALPHA_REFERENCE_ALPHA_OPAQUE or ParticleAlphaReferenceType.PARTICLE_ALPHA_REFERENCE_OPAQUE_OPAQUE ? 1f : 0f);
                u.uAlphaReferenceSoftness = windowed ? new Vector2(softness * 0.5f) : new Vector2(0f, softness);
            }
            u.uRefract = Refract;
            if (Refract)
            {
                u.uRefractAmount = refractAmount.Eval(s);
                u.uRefractBlurRadius = refractBlurRadius;
                u.uRefractBlurBox = refractBlurType == BlurFilterType.BLURFILTER_BOX;
                u.uRefractSolid = refractSolid;
            }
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
            HasStaticUniforms &= minSize.IsLiteral && maxSize.IsLiteral && startFadeSize.IsLiteral && endFadeSize.IsLiteral
                && CenterXOffset.IsLiteral && CenterYOffset.IsLiteral;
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
                    var n = SafeNormalize(normal, Vector3.UnitZ, 1e-12f);
                    var reference = MathF.Abs(n.Z) > 0.1f ? new Vector3(0f, -1f, 0f) : Vector3.UnitZ;
                    var up = SafeNormalize(Vector3.Cross(n, reference), Vector3.UnitY, 1e-12f);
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
            if (into.Capacity < count) into.Capacity = count;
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
    }
}
