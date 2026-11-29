using System;
using System.Collections.Generic;
using System.Numerics;

namespace Fbt.Vfx
{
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

    /// <summary>Bitmask of shader uniforms on a <see cref="SpriteCard"/> that evaluate non-literal inputs per frame.</summary>
    [Flags]
    public enum DynamicUniformFlags
    {
        None = 0,
        LayerUvScaleOffset = 1 << 0, LayerUvRotation = 1 << 1, LayerBlend = 1 << 2, LayerDistortion = 1 << 3, LayerZoom = 1 << 4,
        Overbright = 1 << 5, AddSelf = 1 << 6, Diffuse = 1 << 7, SelfIllum = 1 << 8, Desaturation = 1 << 9,
        HsvShift = 1 << 10, AlphaRemap = 1 << 11, DepthBias = 1 << 12, FeatheringRange = 1 << 13, FeatheringFilter = 1 << 14,
        AlphaRefSoftness = 1 << 15, RefractAmount = 1 << 16, SizeBounds = 1 << 17, CenterOffset = 1 << 18,
        TrailColors = 1 << 19, RopeVMapping = 1 << 20,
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
        /// <summary>Bitmask of uniforms that require per-draw evaluation when <see cref="HasStaticUniforms"/> is false.</summary>
        public DynamicUniformFlags DynamicUniforms { get; protected set; }
        /// <summary>True when Uniforms() produces identical values for every instance of this renderer.</summary>
        public bool HasStaticUniforms { get; protected set; }
        protected virtual bool IsOpaque => false;
        protected virtual bool OverridesFrameZoom => false;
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
            var dyn = DynamicUniformFlags.None;
            if (HsvShiftControlPoint >= 0) dyn |= DynamicUniformFlags.HsvShift;
            if (!overbright.IsLiteral) dyn |= DynamicUniformFlags.Overbright;
            if (!addSelfAmount.IsLiteral) dyn |= DynamicUniformFlags.AddSelf;
            if (!diffuseAmount.IsLiteral) dyn |= DynamicUniformFlags.Diffuse;
            if (!selfIllumAmount.IsLiteral) dyn |= DynamicUniformFlags.SelfIllum;
            if (!desaturation.IsLiteral) dyn |= DynamicUniformFlags.Desaturation;
            if (!alphaMapToZero.IsLiteral || !alphaMapToOne.IsLiteral) dyn |= DynamicUniformFlags.AlphaRemap;
            if (!depthBias.IsLiteral) dyn |= DynamicUniformFlags.DepthBias;
            if (WantsSceneDepth && (!featheringMinDist.IsLiteral || !featheringMaxDist.IsLiteral)) dyn |= DynamicUniformFlags.FeatheringRange;
            if (!featheringFilter.IsLiteral) dyn |= DynamicUniformFlags.FeatheringFilter;
            if (Refract && !refractAmount.IsLiteral) dyn |= DynamicUniformFlags.RefractAmount;
            if (perParticleAlphaReference != SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE && !alphaReferenceSoftness.IsLiteral) dyn |= DynamicUniformFlags.AlphaRefSoftness;
            for (int l = 0; l < Layers.Length; l++)
            {
                var layer = Layers[l];
                if (!layer.ScaleU.IsLiteral || !layer.ScaleV.IsLiteral || !layer.OffsetU.IsLiteral || !layer.OffsetV.IsLiteral) dyn |= DynamicUniformFlags.LayerUvScaleOffset;
                if (!layer.Rotation.IsLiteral) dyn |= DynamicUniformFlags.LayerUvRotation;
                if (!layer.Blend.IsLiteral) dyn |= DynamicUniformFlags.LayerBlend;
                if (!layer.Distortion.IsLiteral) dyn |= DynamicUniformFlags.LayerDistortion;
                if (!layer.ZoomScale.IsLiteral) dyn |= DynamicUniformFlags.LayerZoom;
            }
            DynamicUniforms = dyn;
            HasStaticUniforms = dyn == DynamicUniformFlags.None;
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
        protected bool UsesOpaqueVertexAlpha => perParticleAlphaReference != SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE
            && alphaReferenceType is ParticleAlphaReferenceType.PARTICLE_ALPHA_REFERENCE_ALPHA_OPAQUE or ParticleAlphaReferenceType.PARTICLE_ALPHA_REFERENCE_OPAQUE_OPAQUE;
        protected override bool SortsByDistance => base.SortsByDistance && (IsOpaque || Refract
            || (BlendMode != ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_ADD && BlendMode != ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN));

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
        protected virtual void DrawDynamicUniforms(ParticleSystem s, SpritecardUniforms u, DynamicUniformFlags flags) { }

        /// <summary>Evaluates only the non-literal uniforms flagged in <see cref="DynamicUniforms"/> into <paramref name="u"/>.</summary>
        public void UpdateDynamicUniforms(ParticleSystem s, RenderContext ctx, SpritecardUniforms u)
        {
            var flags = DynamicUniforms;
            if (flags == DynamicUniformFlags.None) return;
            const DynamicUniformFlags layerMask = DynamicUniformFlags.LayerUvScaleOffset | DynamicUniformFlags.LayerUvRotation
                | DynamicUniformFlags.LayerBlend | DynamicUniformFlags.LayerDistortion | DynamicUniformFlags.LayerZoom;
            if ((flags & layerMask) != 0)
            {
                var frameZoom = Vector2.One;
                for (int l = 0; l < TextureLayer.MaxLayers; l++)
                {
                    if (l >= Layers.Length)
                    {
                        u.uLayerUvScaleOffset[l] = new Vector4(1f, 1f, 0f, 0f);
                        u.uLayerUvRotation[l] = u.uLayerBlend[l] = u.uLayerDistortion[l] = u.uLayerZoomScale[l] = 0f;
                        continue;
                    }
                    var layer = Layers[l];
                    if ((flags & DynamicUniformFlags.LayerUvScaleOffset) != 0) u.uLayerUvScaleOffset[l] = new Vector4(layer.ScaleU.Eval(s), layer.ScaleV.Eval(s), layer.OffsetU.Eval(s), layer.OffsetV.Eval(s));
                    if ((flags & DynamicUniformFlags.LayerUvRotation) != 0) { float r = layer.Rotation.Eval(s); u.uLayerUvRotation[l] = layer.HasSheet(ctx) ? r : r * MathF.PI / 180f; }
                    if ((flags & DynamicUniformFlags.LayerBlend) != 0) u.uLayerBlend[l] = layer.Blend.Eval(s);
                    if ((flags & DynamicUniformFlags.LayerDistortion) != 0) u.uLayerDistortion[l] = layer.Distortion.Eval(s);
                    if ((flags & DynamicUniformFlags.LayerZoom) != 0)
                    {
                        float zoom = layer.ZoomScale.Eval(s);
                        u.uLayerZoomScale[l] = zoom - 10f * MathF.Floor(zoom / 10f);
                        if (l == 0) frameZoom.X = Saturate(1f / zoom); else if (l == 1) frameZoom.Y = Saturate(1f / zoom);
                    }
                }
                if ((flags & DynamicUniformFlags.LayerZoom) != 0) u.uFrameZoom = OverridesFrameZoom ? Vector2.One : frameZoom;
            }
            if ((flags & DynamicUniformFlags.Overbright) != 0) u.uOverbrightFactor = overbright.Eval(s);
            if ((flags & DynamicUniformFlags.AddSelf) != 0) u.uAddSelfAmount = 1f + addSelfAmount.Eval(s);
            if ((flags & DynamicUniformFlags.Diffuse) != 0) u.uDiffuseAmount = diffuseAmount.Eval(s);
            if ((flags & DynamicUniformFlags.SelfIllum) != 0) u.uSelfIllumAmount = selfIllumAmount.Eval(s);
            if ((flags & DynamicUniformFlags.Desaturation) != 0) u.uDesaturation = Saturate(desaturation.Eval(s));
            if ((flags & DynamicUniformFlags.HsvShift) != 0) u.uHsvShift = s.ControlPoint(HsvShiftControlPoint).Position + new Vector3(0f, 1f, 1f);
            if ((flags & DynamicUniformFlags.AlphaRemap) != 0)
            {
                float z = alphaMapToZero.Eval(s), o = alphaMapToOne.Eval(s);
                u.uAlphaRemap = new Vector2(1f / (o - z), -z);
            }
            if ((flags & DynamicUniformFlags.DepthBias) != 0) u.uDepthBias = -depthBias.Eval(s);
            if ((flags & DynamicUniformFlags.FeatheringRange) != 0) u.uFeatheringRange = new Vector2(featheringMinDist.Eval(s), featheringMaxDist.Eval(s));
            if ((flags & DynamicUniformFlags.FeatheringFilter) != 0) u.uFeatheringFilter = featheringFilter.Eval(s);
            if ((flags & DynamicUniformFlags.AlphaRefSoftness) != 0)
            {
                float sf = alphaReferenceSoftness.Eval(s);
                u.uAlphaReferenceSoftness = perParticleAlphaRefWindow != SpriteCardPerParticleScale.SPRITECARD_TEXTURE_PP_SCALE_NONE
                    ? new Vector2(sf * 0.5f) : new Vector2(0f, sf);
            }
            if ((flags & DynamicUniformFlags.RefractAmount) != 0) u.uRefractAmount = refractAmount.Eval(s);
            DrawDynamicUniforms(s, u, flags);
        }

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
}
