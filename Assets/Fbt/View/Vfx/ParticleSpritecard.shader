// Port of VRF particle_spritecard.vert.slang and .frag.slang (and spritecard_channels.slang) to URP.
// Fbt.Vfx fills the same instance records VRF uploads (CardInstance, TrailInstance, RopeVertex) and the
// same uniforms (SpritecardUniforms); this shader expands and shades them in Source space (game units,
// Z up) and converts to Unity space only for projection. Source UV (v down) is used throughout and
// flipped to Unity's only where a texture is sampled.
Shader "Fbt/ParticleSpritecard"
{
    Properties
    {
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 10
        _BlendOp ("Op", Float) = 0
        _ZTest ("ZTest", Float) = 4
        _ZWrite ("ZWrite", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Spritecard"
            Blend [_SrcBlend] [_DstBlend]
            BlendOp [_BlendOp]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            // S_PARTICLE_INSTANCED: none = rope vertices (0), card (1), trail (2)
            #pragma multi_compile _ INSTANCED_CARD INSTANCED_TRAIL
            #pragma multi_compile_local _ SIMPLE_CARD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if !defined(SIMPLE_CARD)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif

            #if defined(INSTANCED_CARD)
                #define S_PARTICLE_INSTANCED 1
            #elif defined(INSTANCED_TRAIL)
                #define S_PARTICLE_INSTANCED 2
            #else
                #define S_PARTICLE_INSTANCED 0
            #endif
            #define MAX_LAYERS 5

            // ---------------- Records (Fbt.Vfx CardInstance, TrailInstance, RopeVertex) ----------------
            struct CardInstance { float3 Position; float3 AxisU; float3 AxisV; float4 Color; float4 SheetInputs; float2 Sequences; float4 RotationRadius; float3 FacingAxis; };
            struct TrailInstance { float4 CenterTailAlpha; float4 ColorHead; float2 UvCrop; float4 AxisU; float4 AxisV; float4 SheetInputs; float2 Sequences; float3 FacingAxis; };
            struct RopeVertex { float3 Position; float4 Color; float4 SheetInputs; float3 CornerV; float4 RotationRadius; float3 WidthAxis; float3 FacingAxis; float2 SegmentAlphaRadius; };
            #if S_PARTICLE_INSTANCED == 1
                StructuredBuffer<CardInstance> _CardRecords;
            #elif S_PARTICLE_INSTANCED == 2
                StructuredBuffer<TrailInstance> _TrailRecords;
            #else
                StructuredBuffer<RopeVertex> _RopeRecords;
            #endif

            // ---------------- View (VfxRenderFeature) ----------------
            float4 _VfxCameraPosition;   // Source space; the screen-space view's while drawing one
            float4 _VfxCameraForward;
            float _VfxMetersPerUnit;
            float _VfxScreenSpace;
            float4x4 _VfxScreenViewProj; // Source screen-space view to clip
            float _RecordBase;           // First record index in the streaming record buffer

            // ---------------- Vertex uniforms ----------------
            float uGammaCorrectVertexColors, uDepthBias, uSizeClampAndFade, uViewAngleFade, uClampV;
            float4 uSizeBounds, uViewAngleFadeDots, uCenterOffset, uRopeVMapping;
            float4 uLayerUvScaleOffset[MAX_LAYERS];
            float uLayerUvRotation[MAX_LAYERS];
            float4 uLayerModesA[MAX_LAYERS]; // per particle modes: scale, offset u, offset v, rotation
            float4 uLayerModesB[MAX_LAYERS]; // zoom, distortion, blend, randomize offsets
            float uLayerLookup[MAX_LAYERS];
            float uAnyLayerHasSheet, uAlphaReferenceMode, uAlphaRefWindowMode, uAlphaReference;
            float4 uLayerSheet[MAX_LAYERS];
            float4 uFrameZoom;
            float uAnimationRate, uAnimateInFps, uCropFrames;
            float4 uTrailHeadColorScale, uTrailTailColorScale;
            Texture2D<float4> uSheetCache;
            float uSheetCacheHeight;

            // ---------------- Fragment uniforms ----------------
            float uBlendMode, uOverbrightFactor, uAddSelfAmount, uDiffuseAmount, uSelfIllumAmount, uDesaturation;
            float uBlendFrames, uMaxLuminanceFrameBlend, uLightingMode;
            float4 uHsvShift, uAlphaRemap, uEdgeSoftness;
            float uOutline; float4 uOutlineColor, uOutlineRanges;
            float uFeathering; float4 uFeatheringRange; float uFeatheringFilter;
            float uFogParticles, uSaturateColor, uUnsignedBlendAlpha, uClampLayers;
            float4 uAlphaReferenceOpaque, uAlphaReferenceSoftness;
            float uRefract, uRefractAmount, uRefractBlurRadius, uRefractBlurBox, uRefractSolid;
            float uLayerCount;
            float uLayerChannels[MAX_LAYERS], uLayerBlendMode[MAX_LAYERS], uLayerBlend[MAX_LAYERS], uLayerEffectMode[MAX_LAYERS];
            float uLayerDistortion[MAX_LAYERS], uLayerZoomScale[MAX_LAYERS], uLayerRaw[MAX_LAYERS], uLayerClamp[MAX_LAYERS];
            TEXTURE2D(uTexture);
            #if !defined(SIMPLE_CARD)
                TEXTURE2D(uTextureLayer1); TEXTURE2D(uTextureLayer2); TEXTURE2D(uTextureLayer3); TEXTURE2D(uTextureLayer4);
            #endif
            // Anisotropic filtering keeps tapered/oblique clamped ribbons out of high mips where border alpha bleeds.
            SamplerState sampler_trilinear_repeat_aniso4;
            SamplerState sampler_trilinear_clamp_aniso4;

            static const float3 LumaWeights = float3(0.2125, 0.7154, 0.0721);
            static const float3 LUMA_601 = float3(0.299, 0.587, 0.114);
            float GetLuma(float3 c) { return dot(c, LumaWeights); }
            float Max3(float3 v) { return max(max(v.x, v.y), v.z); }
            float Min3(float3 v) { return min(min(v.x, v.y), v.z); }
            float GlslMod(float a, float b) { return a - b * floor(a / b); }
            int I(float f) { return (int)round(f); }

            float3 SrgbGammaToLinear(float3 c)
            {
                float3 lin = c / 12.92;
                float3 ex = pow(max(c / 1.055 + 0.0521327, 0.0), 2.4);
                return float3(c.r > 0.04045 ? ex.r : lin.r, c.g > 0.04045 ? ex.g : lin.g, c.b > 0.04045 ? ex.b : lin.b);
            }
            float3 SrgbLinearToGamma(float3 c)
            {
                float3 lin = c * 12.92;
                float3 ex = 1.055 * pow(max(c, 0.0), 1.0 / 2.4) - 0.055;
                return float3(c.r <= 0.0031308 ? lin.r : ex.r, c.g <= 0.0031308 ? lin.g : ex.g, c.b <= 0.0031308 ? lin.b : ex.b);
            }

            float3 SourceToUnity(float3 p) { return float3(p.x, p.z, p.y) * _VfxMetersPerUnit; }
            float3 UnityToSource(float3 p) { return float3(p.x, p.z, p.y) / _VfxMetersPerUnit; }

            float4 ToClip(float3 sourcePosition)
            {
                if (_VfxScreenSpace > 0.5)
                {
                    // Built unflipped on the CPU; flipped here as URP flips the camera's projection into a texture.
                    float4 clip = mul(_VfxScreenViewProj, float4(sourcePosition, 1.0));
                    clip.y *= _ProjectionParams.x;
                    return clip;
                }
                return mul(UNITY_MATRIX_VP, float4(SourceToUnity(sourcePosition), 1.0));
            }

            // ======================= Vertex stage =======================

            #define SHEET_COLUMNS 512
            #define NO_FRAME_BLEND (-1.0)
            #define PP_SCALE 0
            #define PP_OFFSET_U 1
            #define PP_OFFSET_V 2
            #define PP_ROTATION 3
            #define PP_ZOOM 4
            #define PP_DISTORTION 5
            #define PP_BLEND 6
            #define PP_RANDOM_U 7
            #define PP_RANDOM_V 8
            static const float PER_PARTICLE_CONTROL_KEYS[9] = { 1.0, 0.2177092, 0.27271673, 0.5249507, 0.3436811, 0.47799698, 0.8085732, 0.30374956, 0.2248184 };
            static const float PER_PARTICLE_LAYER_KEYS[5] = { 5657.411, 169.49466, 59.664104, 19.181442, 3.0533476 };
            static const float PER_PARTICLE_SEQUENCE_LAYER_KEYS[5] = { 33.658, 63.17984, 78.20789, 146.17879, 333.92426 };
            static const float SHEET_RATE_KEYS[5] = { 1.347, 3.5802, 5.734, 832.234, 48.376 };
            #define ALPHA_REFERENCE_KEY 238.84
            #define ALPHA_REF_WINDOW_KEY 84.7456

            #if defined(SIMPLE_CARD)
                struct Varyings
                {
                    float4 positionCS : SV_POSITION;
                    float4 texCoords : TEXCOORD0;
                    nointerpolation float2 frameBlendAndWeight : TEXCOORD1;
                    float4 color : TEXCOORD2;
                    #if S_PARTICLE_INSTANCED != 1
                        float uvWeight : TEXCOORD3;
                    #endif
                };
            #else
                struct Varyings
                {
                    float4 positionCS : SV_POSITION;
                    float4 texCoords : TEXCOORD0;          // vTexCoordOut, vTexCoordNextFrameOut
                    float4 layerUv[4] : TEXCOORD1;         // vLayerUvOut
                    nointerpolation float4 layerControls[5] : TEXCOORD5; // vLayerControlsOut
                    nointerpolation float4 frameBlendAlphaRef : TEXCOORD10; // vFrameBlendOut, vAlphaReferenceOut (flat in VRF; constant per particle)
                    float4 cardUvWeight : TEXCOORD11;      // vCardUvOut, vUvWeightOut
                    float4 color : TEXCOORD12;             // vColor
                    float3 fragPosition : TEXCOORD13;      // vFragPosition (Source)
                };
            #endif

            // The record values every function below reads, as VRF's vertex attributes.
            struct Inputs
            {
                float3 position; float4 positionW; float4 color; float4 sheetInputs; float3 texcoord1;
                float2 segmentAlphaRadius; float3 normal; float4 axisU; float4 axisV; float2 trailUvCrop; float4 texcoord3;
                float2 corner;
            };
            static Inputs IN;

            struct SheetFrame { float4 TileA; float4 TileB; float4 Window; float Blend; };

            float4 FetchSheetTexel(int column, int row) { return uSheetCache.Load(int3(column, row, 0)); }

            float4 WidenTile(float4 narrowed, float4 window)
            {
                float2 size = (narrowed.zw - narrowed.xy) / (window.zw - window.xy);
                float2 origin = narrowed.xy - window.xy * size;
                return float4(origin, origin + size);
            }

            SheetFrame FetchSheetFrame(float2 sheet, float sequence, float rate)
            {
                if (sequence - sheet.y >= 0.0) sequence = 0.0;
                int row = (int)sheet.x + 3 * (int)sequence;
                row = (int)GlslMod((float)row, uSheetCacheHeight);
                float4 header = FetchSheetTexel(0, row);
                float lengthScale = uAnimateInFps > 0.5 ? ((16.0 / 65535.0) / header.y) : 1.0;
                float position = lengthScale * float(SHEET_COLUMNS) * 0.5 * (IN.sheetInputs.z * rate) * uAnimationRate;
                float column = 2.0 * floor(position);
                if (header.z > 0.0) column = min(float(SHEET_COLUMNS - 2), column);
                int texel = (int)GlslMod(column, float(SHEET_COLUMNS));
                float4 timing = FetchSheetTexel(texel, row);
                float4 narrowedA = FetchSheetTexel(texel, row + 1);
                float4 window = FetchSheetTexel(texel + 1, row + 1);
                float4 narrowedB = FetchSheetTexel(texel, row + 2);
                SheetFrame frame;
                frame.TileA = WidenTile(narrowedA, window);
                frame.TileB = WidenTile(narrowedB, window);
                frame.Window = window;
                frame.Blend = lerp(timing.x, timing.w, frac(position));
                return frame;
            }

            float4 PlaceInSheet(float2 cardUv, float blend, float zoom, float4 scaleOffset)
            {
                float2 zoomed = (cardUv - 0.5) * zoom + 0.5;
                float2 placedA = lerp(cardUv, zoomed, 0.5 + 0.5 * blend);
                float2 placedB = lerp(cardUv, zoomed, 0.5 * blend);
                return float4(placedA / scaleOffset.xy + scaleOffset.zw, placedB / scaleOffset.xy + scaleOffset.zw);
            }

            float4 CropPullDirection(float4 placed)
            {
                float4 so = uLayerUvScaleOffset[0];
                return (so.zwzw - placed) * 2.0 + so.xyxy;
            }

            float4 ResolveInTiles(SheetFrame frame, float4 placed)
            {
                return float4(frame.TileA.xy + placed.xy * (frame.TileA.zw - frame.TileA.xy),
                              frame.TileB.xy + placed.zw * (frame.TileB.zw - frame.TileB.xy));
            }

            struct ParticleInputs { float Alpha; float Radius; float3 Rotation; };

            float PerParticleValue(int mode, float key, ParticleInputs inputs)
            {
                float random = frac(IN.sheetInputs.x * key);
                float age = IN.sheetInputs.z;
                switch (mode)
                {
                    case 1: return age + 1.0;
                    case 2: return age * uAnimationRate + 1.0;
                    case 3: return IN.sheetInputs.y;
                    case 4: return IN.sheetInputs.w;
                    case 5: return inputs.Alpha;
                    case 6: return inputs.Radius;
                    case 7: return inputs.Rotation.x;
                    case 8: return inputs.Rotation.y;
                    case 9: return inputs.Rotation.z;
                    case 10: return random;
                    case 11: return (random - 0.5) * 2.0;
                    case 12: return age * random + 1.0;
                    case 13: { float sr = (random - 0.5) * 2.0; return age * sr + sign(sr); }
                }
                return 1.0;
            }

            bool LayerHasSheet(int layer) { return uLayerSheet[layer].y > 0.0; }
            bool LayerRandomizesOffsets(int layer) { return uLayerModesB[layer].w > 0.5; }

            int LayerMode(int layer, int control)
            {
                if (control < 4) return I(uLayerModesA[layer][control]);
                return I(uLayerModesB[layer][control - 4]);
            }

            float LayerKey(int layer, int control)
            {
                float layerKey = uAnyLayerHasSheet > 0.5 ? PER_PARTICLE_SEQUENCE_LAYER_KEYS[layer] : PER_PARTICLE_LAYER_KEYS[layer];
                return layerKey * PER_PARTICLE_CONTROL_KEYS[control];
            }

            float LayerValue(int layer, int control, ParticleInputs inputs) { return PerParticleValue(LayerMode(layer, control), LayerKey(layer, control), inputs); }

            float LayerSheetRate(int layer, ParticleInputs inputs)
            {
                float rate = uLayerUvRotation[layer] * PerParticleValue(LayerMode(layer, PP_ROTATION), SHEET_RATE_KEYS[layer], inputs);
                return rate == 0.0 ? 1.0 : rate;
            }

            float2 LayerRandomOffset(int layer)
            {
                if (!LayerRandomizesOffsets(layer)) return 0.0;
                return frac(IN.sheetInputs.x * float2(LayerKey(layer, PP_RANDOM_U), LayerKey(layer, PP_RANDOM_V)));
            }

            float2 PlaceOffSheet(float2 cardUv, int layer, ParticleInputs inputs)
            {
                float4 so = uLayerUvScaleOffset[layer];
                float2 c = cardUv - 0.5;
                float rotation = uLayerUvRotation[layer] * LayerValue(layer, PP_ROTATION, inputs);
                float2 rotated = c;
                if (rotation != 0.0)
                {
                    float s = sin(rotation), co = cos(rotation);
                    rotated = float2(c.x * co - c.y * s, c.x * s + c.y * co);
                }
                float2 offset = so.zw * float2(LayerValue(layer, PP_OFFSET_U, inputs), LayerValue(layer, PP_OFFSET_V, inputs));
                float2 origin = offset + 0.5;
                float2 wrapped = origin - floor(origin);
                return (rotated / so.xy) * (1.0 / LayerValue(layer, PP_SCALE, inputs)) + wrapped + LayerRandomOffset(layer);
            }

            float4 LookupControls(int layer, ParticleInputs inputs)
            {
                float4 so = uLayerUvScaleOffset[layer];
                if (LayerHasSheet(layer)) return float4(so.z, so.w / so.y, 1.0 / so.x, 1.0);
                float2 offset = so.zw * float2(LayerValue(layer, PP_OFFSET_U, inputs), LayerValue(layer, PP_OFFSET_V, inputs)) + LayerRandomOffset(layer);
                float2 inverseScale = 1.0 / (so.xy * LayerValue(layer, PP_SCALE, inputs));
                return float4(offset.x, offset.y * inverseScale.y, inverseScale.x, LayerValue(layer, PP_BLEND, inputs));
            }

            float4 LayerControls(int layer, ParticleInputs inputs)
            {
                if (uLayerLookup[layer] > 0.5) return LookupControls(layer, inputs);
                if (LayerHasSheet(layer)) return float4(1.0, 1.0, 0.0, 0.0);
                float weight = LayerValue(layer, PP_DISTORTION, inputs) * LayerValue(layer, PP_BLEND, inputs);
                return float4(LayerValue(layer, PP_ZOOM, inputs), weight, 0.0, 0.0);
            }

            float LayerFrameZoom(int layer) { return layer == 0 ? uFrameZoom.x : layer == 1 ? uFrameZoom.y : 1.0; }

            float ViewAngleFade(float3 facingAxis, float3 position)
            {
                float facing = abs(dot(normalize(facingAxis), normalize(_VfxCameraPosition.xyz - position)));
                return 1.0 - smoothstep(uViewAngleFadeDots.x, uViewAngleFadeDots.y, facing);
            }

            float4 DistanceFade(float4 color, float radius, float distance)
            {
                float fadeStart = uSizeBounds.y * distance;
                if (radius <= fadeStart) return color;
                if (radius > uSizeBounds.z * distance) return 0.0;
                return color * (1.0 - (radius - fadeStart) / (distance * (uSizeBounds.z - uSizeBounds.y)));
            }

            float ClampSize(float radius, float distance) { return min(max(radius, uSizeBounds.x * distance), uSizeBounds.w * distance); }

            float2 CardUvOfCorner(float2 corner)
            {
            #if S_PARTICLE_INSTANCED == 2
                return corner * IN.trailUvCrop * 0.5 + 0.5;
            #elif S_PARTICLE_INSTANCED == 1
                return float2((corner.x + 1.0) * 0.5, (1.0 - corner.y) * 0.5);
            #else
                return (1.0 - corner) * 0.5;
            #endif
            }

            float2 PlayedSequences()
            {
            #if S_PARTICLE_INSTANCED
                return IN.texcoord1.xy;
            #else
                return 0.0;
            #endif
            }

            float2 SheetlessCardUv(float2 cardUv)
            {
                float2 layerUv = cardUv;
            #if S_PARTICLE_INSTANCED == 0
                if (uAnyLayerHasSheet < 0.5 && uRopeVMapping.y > 0.0)
                {
                    float ropeV = (IN.texcoord1.z + uRopeVMapping.x) * uRopeVMapping.y;
                    layerUv.y = uClampV > 0.5 ? saturate(ropeV) : ropeV;
                }
            #endif
                return layerUv;
            }

            ParticleInputs GetParticleInputs()
            {
                ParticleInputs inputs;
            #if S_PARTICLE_INSTANCED == 1
                inputs.Alpha = IN.color.a; inputs.Radius = IN.texcoord3.w; inputs.Rotation = IN.texcoord3.xyz;
            #elif S_PARTICLE_INSTANCED == 2
                inputs.Alpha = IN.positionW.w; inputs.Radius = IN.axisV.w; inputs.Rotation = 0.0;
            #else
                inputs.Alpha = IN.segmentAlphaRadius.x; inputs.Radius = IN.segmentAlphaRadius.y; inputs.Rotation = IN.texcoord3.xyz;
            #endif
                return inputs;
            }

            struct FirstLayer { float4 Uvs; float2 CropPull; float Blend; };

            FirstLayer PlaceFirstLayer(float2 layerUv, float2 cardUv, float sequence, ParticleInputs inputs)
            {
                FirstLayer first;
                first.CropPull = 0.0;
                first.Blend = NO_FRAME_BLEND;
                if (!LayerHasSheet(0))
                {
                    first.Uvs = PlaceOffSheet(layerUv, 0, inputs).xyxy;
                    return first;
                }
                SheetFrame frame = FetchSheetFrame(uLayerSheet[0].xy, sequence, LayerSheetRate(0, inputs));
                float4 placed = PlaceInSheet(cardUv, frame.Blend, LayerFrameZoom(0), uLayerUvScaleOffset[0]);
                if (uCropFrames > 0.5)
                {
                    float4 direction = CropPullDirection(placed);
                #if S_PARTICLE_INSTANCED == 1
                    float2 edge = lerp(frame.Window.zw, frame.Window.xy, step(0.0, direction.xy));
                #else
                    float2 edge = lerp(float2(frame.Window.z, 1.0), float2(frame.Window.x, 0.0), step(0.0, direction.xy));
                #endif
                    first.CropPull = clamp((edge - placed.xy) / direction.xy, 0.0, 1.0);
                    placed += direction * first.CropPull.xyxy;
                }
                first.Uvs = ResolveInTiles(frame, placed);
                first.Blend = frame.Blend;
                return first;
            }

            #if !defined(SIMPLE_CARD)
                float WriteLaterLayerUvs(inout Varyings o, float2 layerUv, float2 cardUv, float laterSequence, float2 cropPull, ParticleInputs inputs)
                {
                    float secondBlend = NO_FRAME_BLEND;
                    [unroll] for (int layer = 1; layer < MAX_LAYERS; ++layer)
                    {
                        float4 uvs = 0.0;
                        if (layer < (int)uLayerCount)
                        {
                            if (LayerHasSheet(layer))
                            {
                                SheetFrame frame = FetchSheetFrame(uLayerSheet[layer].xy, laterSequence, LayerSheetRate(layer, inputs));
                                float4 placed = PlaceInSheet(cardUv, frame.Blend, LayerFrameZoom(layer), uLayerUvScaleOffset[layer]);
                                placed += CropPullDirection(placed) * cropPull.xyxy;
                                uvs = ResolveInTiles(frame, placed);
                                if (layer == 1) secondBlend = frame.Blend;
                            }
                            else
                            {
                                uvs = PlaceOffSheet(layerUv, layer, inputs).xyxy;
                            }
                        }
                        o.layerUv[layer - 1] = uvs;
                    }
                    return secondBlend;
                }
            #endif

            float4 CardColor(float2 corner)
            {
            #if S_PARTICLE_INSTANCED == 2
                bool isHead = corner.y < 0.0;
                float3 colorScale = isHead ? uTrailHeadColorScale.rgb : uTrailTailColorScale.rgb;
                float alpha = isHead ? IN.color.a : IN.positionW.w;
                float4 color = float4(saturate(IN.color.rgb * colorScale), alpha);
            #else
                float4 color = IN.color;
            #endif
                if (uGammaCorrectVertexColors > 0.5) color.rgb = SrgbGammaToLinear(color.rgb);
                return color;
            }

            void CardCenterAndRadius(float2 corner, out float3 center, out float radius)
            {
            #if S_PARTICLE_INSTANCED == 1
                center = IN.position; radius = IN.texcoord3.w;
            #elif S_PARTICLE_INSTANCED == 2
                bool isHead = corner.y < 0.0;
                center = IN.positionW.xyz + IN.axisV.xyz * corner.y;
                radius = isHead ? IN.axisU.w : IN.axisV.w;
            #else
                center = IN.position;
                radius = IN.texcoord3.w;
            #endif
            }

            float WeightRibbonUvs(inout Varyings o, float radius)
            {
            #if S_PARTICLE_INSTANCED == 1
                return 1.0;
            #else
                float weight = uAlphaReference > 0.5 ? 1.0 : radius;
                o.texCoords.xz *= weight;
                #if !defined(SIMPLE_CARD)
                    [unroll] for (int layer = 0; layer < MAX_LAYERS - 1; ++layer) o.layerUv[layer].xz *= weight;
                #endif
                return weight;
            #endif
            }

            float4 FadeCard(float4 color, float3 center, inout float radius)
            {
                if (uViewAngleFade > 0.5) color.a *= ViewAngleFade(IN.normal, center);
                if (uSizeClampAndFade > 0.5)
                {
                    float cameraDistance = length(_VfxCameraPosition.xyz - center);
                    color = DistanceFade(color, radius, cameraDistance);
                    radius = ClampSize(radius, cameraDistance);
                }
                return color;
            }

            float3 CardWorldPosition(float2 corner, float3 center, float radius, float alpha, float2 cropPull)
            {
            #if S_PARTICLE_INSTANCED == 1
                if (alpha < 1.0 / 255.0) radius = 0.0;
                float2 croppedCorner = corner * (1.0 - cropPull * 2.0);
                return center + (IN.axisU.xyz * (croppedCorner.x + uCenterOffset.x) + IN.axisV.xyz * (croppedCorner.y + uCenterOffset.y)) * radius;
            #elif S_PARTICLE_INSTANCED == 2
                float across = corner.x * (1.0 - cropPull.x * 2.0);
                return center + IN.axisU.xyz * (across * radius);
            #else
                return center + IN.axisU.xyz * (radius * (1.0 - cropPull.x * 2.0));
            #endif
            }

            #if !defined(SIMPLE_CARD)
                float2 CroppedCardUv(float2 corner, float2 cardUv, float2 cropPull)
                {
                #if S_PARTICLE_INSTANCED == 1
                    float2 c = corner * (1.0 - cropPull * 2.0);
                    return float2((c.x + 1.0) * 0.5, (1.0 - c.y) * 0.5);
                #else
                    return cardUv;
                #endif
                }
            #endif

            float4 ProjectCard(float3 positionWs)
            {
                float4 position = ToClip(positionWs);
                if (uDepthBias != 0.0)
                {
                    float4 biased = ToClip(positionWs + _VfxCameraForward.xyz * uDepthBias);
                #if defined(UNITY_REVERSED_Z)
                    float nearZ = max(position.w * 0.9999, position.z);
                    if (biased.w <= 1e-4) position.z = uDepthBias < 0.0 ? nearZ : 0.0;
                    else position.z = clamp(position.w * (biased.z / biased.w), 0.0, nearZ);
                #else
                    float nearZ = min(position.w * 0.0001, position.z);
                    if (biased.w <= 1e-4) position.z = uDepthBias < 0.0 ? nearZ : position.w;
                    else position.z = clamp(position.w * (biased.z / biased.w), nearZ, position.w);
                #endif
                }
                return position;
            }

            void LoadRecord(uint vertexId)
            {
                uint recordBase = (uint)_RecordBase;
                uint corner = vertexId & 3u;
                uint quadIdx = vertexId >> 2;
            #if S_PARTICLE_INSTANCED
                IN.corner = float2(float(corner >> 1) * 2.0 - 1.0, 1.0 - float(corner & 1u) * 2.0);
                #if S_PARTICLE_INSTANCED == 1
                    CardInstance r = _CardRecords[recordBase + quadIdx];
                    IN.position = r.Position; IN.axisU = float4(r.AxisU, 0); IN.axisV = float4(r.AxisV, 0); IN.color = r.Color;
                    IN.sheetInputs = r.SheetInputs; IN.texcoord1 = float3(r.Sequences, 0); IN.texcoord3 = r.RotationRadius; IN.normal = r.FacingAxis;
                #else
                    TrailInstance r = _TrailRecords[recordBase + quadIdx];
                    IN.positionW = r.CenterTailAlpha; IN.color = r.ColorHead; IN.trailUvCrop = r.UvCrop; IN.axisU = r.AxisU; IN.axisV = r.AxisV;
                    IN.sheetInputs = r.SheetInputs; IN.texcoord1 = float3(r.Sequences, 0); IN.normal = r.FacingAxis;
                #endif
            #else
                // 2 centerline samples per quad: sample 0 = start (corner 0, 2), sample 1 = end (corner 1, 3); side = -1 (0,1) or +1 (2,3).
                RopeVertex r = _RopeRecords[recordBase + quadIdx * 2u + (corner & 1u)];
                float side = corner >= 2u ? 1.0 : -1.0;
                IN.position = r.Position; IN.color = r.Color; IN.sheetInputs = r.SheetInputs;
                IN.texcoord1 = float3(side, r.CornerV.y, r.CornerV.z);
                IN.texcoord3 = r.RotationRadius; IN.axisU = float4(r.WidthAxis * side, 0);
                IN.normal = r.FacingAxis; IN.segmentAlphaRadius = r.SegmentAlphaRadius;
                IN.corner = float2(side, r.CornerV.y);
            #endif
            }

            Varyings vert(uint vertexId : SV_VertexID)
            {
                IN = (Inputs)0;
                LoadRecord(vertexId);
                Varyings o = (Varyings)0;
                float2 corner = IN.corner;
                float2 cardUv = CardUvOfCorner(corner);
                float2 sequences = PlayedSequences();
                float2 layerUv = SheetlessCardUv(cardUv);
                ParticleInputs inputs = GetParticleInputs();
            #if defined(SIMPLE_CARD)
                FirstLayer first = PlaceFirstLayer(layerUv, cardUv, sequences.x, inputs);
                o.texCoords = first.Uvs;
                o.frameBlendAndWeight = float2(first.Blend, LayerControls(0, inputs).y);
                float4 color = CardColor(corner);
                float3 center; float radius;
                CardCenterAndRadius(corner, center, radius);
                #if S_PARTICLE_INSTANCED != 1
                    o.uvWeight = WeightRibbonUvs(o, radius);
                #endif
                color = FadeCard(color, center, radius);
                float3 positionWs = CardWorldPosition(corner, center, radius, color.a, first.CropPull);
                o.color = color;
                o.positionCS = ProjectCard(positionWs);
                return o;
            #else
                [unroll] for (int layer = 0; layer < MAX_LAYERS; ++layer)
                    o.layerControls[layer] = layer < (int)uLayerCount ? LayerControls(layer, inputs) : 0.0;
                FirstLayer first = PlaceFirstLayer(layerUv, cardUv, sequences.x, inputs);
                o.texCoords = first.Uvs;
                float secondBlend = WriteLaterLayerUvs(o, layerUv, cardUv, sequences.y, first.CropPull, inputs);
                o.frameBlendAlphaRef.xy = float2(first.Blend, secondBlend);
                float4 color = CardColor(corner);
                float3 center; float radius;
                CardCenterAndRadius(corner, center, radius);
                #if S_PARTICLE_INSTANCED != 1
                    o.cardUvWeight.z = WeightRibbonUvs(o, radius);
                #endif
                color = FadeCard(color, center, radius);
                float3 positionWs = CardWorldPosition(corner, center, radius, color.a, first.CropPull);
                o.frameBlendAlphaRef.zw = float2(1.0 - PerParticleValue(I(uAlphaReferenceMode), ALPHA_REFERENCE_KEY, inputs),
                    PerParticleValue(I(uAlphaRefWindowMode), ALPHA_REF_WINDOW_KEY, inputs));
                o.cardUvWeight.xy = CroppedCardUv(corner, cardUv, first.CropPull);
                o.color = color;
                o.positionCS = ProjectCard(positionWs);
                o.fragPosition = positionWs;
                // Lighting: VRF lights each vertex with the scene; here every particle takes VRF's light without
                // a map (ambient 1, no sun), so the diffuse amount scales the colour as a plain factor.
                return o;
            #endif
            }

            // ======================= Fragment stage =======================

            #define BLEND_MODE_MOD2X 5
            static const float3 MOD2X_BASE_BIAS = float3(1.5, 2.5, 1.5) / 256.0;
            static const float OUTPUT_BLEND_MODE_ALPHA_FACTOR[7] = { 1.0, 0.0, -1.0, 0.5, -0.5, 1.0, 1.0 };
            static const float2 MASK_RAMP_FLAGS[15] = {
                float2(1, 0), float2(0, 0), float2(0, 1), float2(0, 0), float2(1, 0),
                float2(1, 0), float2(0, 0), float2(0, 1), float2(0, 0), float2(1, 0),
                float2(1, 0), float2(1, 0), float2(0, 0), float2(0, 0), float2(0, 0) };

            float4 SampleTexture(Texture2D t, int layer, float2 uv)
            {
                float2 unityUv = float2(uv.x, 1.0 - uv.y); // Source v runs down the texture
                float4 c;
                if (LayerHasSheet(layer))
                {
                    // Source 2 sprite sheets cap NumMipLevels at 1-3 so tile interiors/neighbours never bleed across mip levels.
                    if (uLayerClamp[layer] > 0.5)
                    {
                        float lod = min(t.CalculateLevelOfDetail(sampler_trilinear_clamp_aniso4, unityUv), 2.0);
                        c = t.SampleLevel(sampler_trilinear_clamp_aniso4, unityUv, lod);
                    }
                    else
                    {
                        float lod = min(t.CalculateLevelOfDetail(sampler_trilinear_repeat_aniso4, unityUv), 2.0);
                        c = t.SampleLevel(sampler_trilinear_repeat_aniso4, unityUv, lod);
                    }
                }
                else
                {
                    c = uLayerClamp[layer] > 0.5 ? t.Sample(sampler_trilinear_clamp_aniso4, unityUv) : t.Sample(sampler_trilinear_repeat_aniso4, unityUv);
                }
                // Textures are imported sRGB; a layer VRF reads as stored is re-encoded.
                if (uLayerRaw[layer] > 0.5) c.rgb = SrgbLinearToGamma(c.rgb);
                return c;
            }

            float4 SampleLayer(int layer, float2 uv)
            {
            #if defined(SIMPLE_CARD)
                return SampleTexture(uTexture, 0, uv);
            #else
                if (layer == 1) return SampleTexture(uTextureLayer1, 1, uv);
                if (layer == 2) return SampleTexture(uTextureLayer2, 2, uv);
                if (layer == 3) return SampleTexture(uTextureLayer3, 3, uv);
                if (layer == 4) return SampleTexture(uTextureLayer4, 4, uv);
                return SampleTexture(uTexture, 0, uv);
            #endif
            }

            float4 ApplyChannelMask(float4 accum, float4 layer, int maskMode, float sub)
            {
                switch (maskMode)
                {
                    case 0: return float4(layer.rgb, lerp(accum.a, 0.0, sub));
                    case 2: return float4(lerp(accum.rgb, 0.0, sub), layer.a);
                    case 3: return float4(layer.rgb, accum.a * layer.a);
                    case 4: return float4(lerp(accum.rgb, layer.rgb, layer.a), accum.a);
                    case 5: return float4(lerp(accum.rgb, layer.rgb, dot(layer.rgb, LUMA_601)), accum.a);
                    case 6: return float4(layer.rgb, dot(layer.rgb, LUMA_601));
                    case 7: return float4(lerp(accum.rgb, 0.0, sub), dot(layer.rgb, LUMA_601));
                    case 8: return float4(accum.rgb, accum.a * dot(layer.rgb, LUMA_601));
                    case 9: return float4(layer.r, lerp(float3(layer.r, layer.r, accum.a), 0.0, sub));
                    case 10: return float4(lerp(layer.g, 0.0, sub), layer.g, lerp(float2(layer.g, accum.a), 0.0, sub));
                    case 11: return float4(lerp(float2(layer.b, layer.b), 0.0, sub), layer.b, lerp(accum.a, 0.0, sub));
                    case 12: return float4(layer.r, lerp(float2(layer.r, layer.r), 0.0, sub), layer.r);
                    case 13: return float4(lerp(layer.g, 0.0, sub), layer.g, lerp(layer.g, 0.0, sub), layer.g);
                    case 14: return float4(lerp(float2(layer.b, layer.b), 0.0, sub), layer.b, layer.b);
                }
                return layer;
            }

            float4 ApplyLayerBlend(float4 accum, float4 masked, int blendMode)
            {
                switch (blendMode)
                {
                    case 1: return accum * masked * 2.0;
                    case 2: return masked;
                    case 3: return accum + masked;
                    case 4: return accum - masked;
                    case 5: return (accum + masked) * 0.5;
                    case 6: return float4(accum.rgb * GetLuma(masked.rgb), masked.a);
                }
                return accum * masked;
            }

            #if !defined(SIMPLE_CARD)
                float4 ZoomSample(int layer, float2 uv, float rate)
                {
                    float phase = frac(rate);
                    float eased = phase / (-0.4 * (1.0 - phase) + 1.0);
                    float2 c = uv - 0.5;
                    float4 wide = SampleLayer(layer, c * lerp(4.0, 1.0, eased) + 0.5);
                    float4 tight = SampleLayer(layer, c * lerp(1.0, 0.0625, eased) + 0.5);
                    return lerp(tight, wide, eased * eased);
                }

                float4 DistortPrevious(int previousLayer, float4 source, float2 previousUv, float strength)
                {
                    float2 offset = (SrgbLinearToGamma(source.rgb).xy - 0.5) * 2.0;
                    return SampleLayer(previousLayer, previousUv - offset * (strength * 0.125 * source.a));
                }

                float4 SampleGradientRamp(int layer, float4 previous, int maskMode, float4 controls)
                {
                    float2 flags = MASK_RAMP_FLAGS[maskMode];
                    float4 source = lerp(lerp(float4(previous.rgb * previous.aaa, 1.0), previous, flags.x), previous.aaaa, flags.y);
                    float luma = GetLuma(SrgbLinearToGamma(source.rgb));
                    float4 ramp = SampleLayer(layer, float2((luma + controls.x) * controls.z, controls.y));
                    return lerp(float4(ramp.rgb, previous.a), float4(ramp.rgb, dot(ramp.rgb, LUMA_601)), flags.y);
                }

                float3 ApplyHsvShift(float3 sourceColor)
                {
                    float overbright = max(Max3(sourceColor), 1.0);
                    float3 rgb = saturate(sourceColor / overbright);
                    float valueMax = Max3(rgb);
                    float chroma = valueMax - Min3(rgb);
                    float3 hsv = float3(0.0, 0.0, valueMax);
                    if (chroma != 0.0)
                    {
                        float3 distance = (valueMax - rgb) / chroma;
                        float3 delta = distance - distance.zxy;
                        if (rgb.r >= valueMax) hsv = float3(delta.z, chroma / valueMax, valueMax);
                        else if (rgb.g >= valueMax) hsv = float3(delta.x + 2.0, chroma / valueMax, valueMax);
                        else hsv = float3(delta.y + 4.0, chroma / valueMax, valueMax);
                        hsv.x = frac(hsv.x * (1.0 / 6.0));
                    }
                    float hue = frac(hsv.x + uHsvShift.x);
                    float2 satVal = saturate(hsv.yz * uHsvShift.yz);
                    if (satVal.x == 0.0) return satVal.y * overbright;
                    float sector = hue * 6.0;
                    float index = floor(sector);
                    float f = sector - index;
                    float p = satVal.y * (1.0 - satVal.x);
                    float q = satVal.y * (1.0 - satVal.x * f);
                    float t = satVal.y * (1.0 - satVal.x * (1.0 - f));
                    if (index == 0.0) return float3(satVal.y, t, p) * overbright;
                    if (index == 1.0) return float3(q, satVal.y, p) * overbright;
                    if (index == 2.0) return float3(p, satVal.y, t) * overbright;
                    if (index == 3.0) return float3(p, q, satVal.y) * overbright;
                    if (index == 4.0) return float3(t, p, satVal.y) * overbright;
                    return float3(satVal.y, p, q) * overbright;
                }

                float4 LayerUvs(Varyings i, int layer)
                {
                    float4 uvs = layer == 0 ? i.texCoords : i.layerUv[clamp(layer - 1, 0, 3)];
                    #if S_PARTICLE_INSTANCED != 1
                        uvs.xz /= i.cardUvWeight.z;
                    #endif
                    return uvs;
                }

                float LayerFrameBlend(Varyings i, int layer) { return layer == 0 ? i.frameBlendAlphaRef.x : layer == 1 ? i.frameBlendAlphaRef.y : NO_FRAME_BLEND; }

                float RampAcross(float distance, float width) { return width > 0.0 ? saturate(distance / width) : float(distance > 0.0); }

                float AlphaReference(Varyings i, float textureAlpha, float vertexAlpha)
                {
                    float threshold = i.frameBlendAlphaRef.z, window = i.frameBlendAlphaRef.w;
                    float band = min(RampAcross(textureAlpha - threshold, uAlphaReferenceSoftness.y),
                                     RampAcross(threshold + window - textureAlpha, uAlphaReferenceSoftness.x));
                    return max(uAlphaReferenceOpaque.x, textureAlpha) * band * max(uAlphaReferenceOpaque.y, vertexAlpha);
                }
            #endif

            float4 SampleFrames(int layer, float2 uv, float2 uvNext, float frameBlend)
            {
                float3 mod2xBias = (layer == 0 && I(uBlendMode) == BLEND_MODE_MOD2X) ? MOD2X_BASE_BIAS : 0.0;
                float4 texel = SampleLayer(layer, uv);
                texel.rgb -= mod2xBias;
                if (uBlendFrames < 0.5 || layer >= 2 || frameBlend <= 0.0) return texel;
                float4 nextFrame = SampleLayer(layer, uvNext);
                nextFrame.rgb -= mod2xBias;
                if (layer == 0 && uMaxLuminanceFrameBlend > 0.5)
                {
                    float weight = (1.0 - frameBlend) * sqrt(max(0.001, GetLuma(texel.rgb)));
                    float nextWeight = frameBlend * sqrt(max(0.001, GetLuma(nextFrame.rgb)));
                    return (texel * weight + nextFrame * nextWeight) / (weight + nextWeight);
                }
                return lerp(texel, nextFrame, frameBlend);
            }

            float4 FoldLayer(float4 accum, float4 layer, int index, float blendWeight)
            {
                int maskMode = I(uLayerChannels[index]);
                int blendMode = I(uLayerBlendMode[index]);
                if (maskMode == 1 && blendMode == 0 && abs(uLayerBlend[index] - 1.0) < 0.001 && abs(blendWeight - 1.0) < 0.001)
                {
                    float4 fast = index == 0 ? layer : accum * layer;
                    return uClampLayers > 0.5 ? saturate(fast) : max(fast, 0.0);
                }
                float sub = float(blendMode == 4);
                float4 masked = ApplyChannelMask(accum, layer, maskMode, sub);
                float4 blended = ApplyLayerBlend(accum, masked, blendMode);
                float4 faded = lerp(accum, blended, uLayerBlend[index] * blendWeight);
                return uClampLayers > 0.5 ? saturate(faded) : max(faded, 0.0);
            }

            #if !defined(SIMPLE_CARD)
                float4 CompositeLayers(Varyings i)
                {
                    float4 accum = 1.0;
                    float2 previousUv = LayerUvs(i, 0).xy;
                    int previousLayer = 0;
                    // shortcut: no motion vector sheets (MotionFlows is zero), as no effect here has one.
                    [unroll] for (int l = 0; l < MAX_LAYERS; ++l)
                    {
                        if (l >= (int)uLayerCount) break;
                        int effectMode = I(uLayerEffectMode[l]);
                        float4 uvs = LayerUvs(i, l);
                        float2 layerUv = uvs.xy, layerUvNext = uvs.zw;
                        float frameBlend = max(LayerFrameBlend(i, l), 0.0);
                        float4 layer = 0.0;
                        if (effectMode != 1 && effectMode != 4 && !(effectMode == 2 && l > 0))
                            layer = SampleFrames(l, layerUv, layerUvNext, frameBlend);
                        float4 controls = i.layerControls[l];
                        bool distorts = effectMode == 3 || effectMode == 4;
                        if (effectMode == 1 || effectMode == 4) layer = ZoomSample(l, layerUv, uLayerZoomScale[l] * controls.x);
                        if (distorts) layer = DistortPrevious(previousLayer, layer, previousUv, uLayerDistortion[l] * controls.y);
                        previousUv = layerUv;
                        previousLayer = l;
                        int maskMode = I(uLayerChannels[l]);
                        float blendWeight = distorts ? 1.0 : controls.y;
                        if (effectMode == 2)
                        {
                            layer = SampleGradientRamp(l, l == 0 ? layer : accum, maskMode, controls);
                            blendWeight = controls.w;
                        }
                        accum = FoldLayer(accum, layer, l, blendWeight);
                    }
                    return accum;
                }

                float2 ScreenUv(float4 positionCS) { return positionCS.xy / _ScaledScreenParams.xy; }

                float3 SampleRefraction(float4 positionCS, float4 texel)
                {
                    float2 pixelSize = _CameraOpaqueTexture_TexelSize.xy;
                    float2 offset = (texel.xy - 0.5) * 2.0 * (uRefractAmount * texel.a);
                    // VRF's offset is in GL screen space (v up); screen uv runs down on D3D unless the target is flipped.
                    #if UNITY_UV_STARTS_AT_TOP
                        if (_ProjectionParams.x > 0.0) offset.y = -offset.y;
                    #endif
                    float2 uv = ScreenUv(positionCS) - offset;
                    int radius = I(uRefractBlurRadius);
                    if (radius <= 0) return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb;
                    float2 stepUv = pixelSize * max(1.0, uRefractBlurRadius * 0.75);
                    bool isBox = uRefractBlurBox > 0.5;
                    float wCorner = isBox ? (1.0 / 9.0) : (1.0 / 16.0);
                    float wEdge   = isBox ? (1.0 / 9.0) : (2.0 / 16.0);
                    float wCenter = isBox ? (1.0 / 9.0) : (4.0 / 16.0);
                    float3 sum = SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb * wCenter;
                    sum += (SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2(-stepUv.x, 0.0), 0).rgb
                          + SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2( stepUv.x, 0.0), 0).rgb
                          + SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2(0.0, -stepUv.y), 0).rgb
                          + SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2(0.0,  stepUv.y), 0).rgb) * wEdge;
                    sum += (SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2(-stepUv.x, -stepUv.y), 0).rgb
                          + SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2( stepUv.x, -stepUv.y), 0).rgb
                          + SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2(-stepUv.x,  stepUv.y), 0).rgb
                          + SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv + float2( stepUv.x,  stepUv.y), 0).rgb) * wCorner;
                    return sum;
                }

                void ApplyOutline(float rawAlpha, inout float3 color, inout float alpha)
                {
                    if (uAlphaReference > 0.5 || uOutline < 0.5 || rawAlpha < uOutlineRanges.x || rawAlpha > uOutlineRanges.w) return;
                    float ramp = rawAlpha <= uOutlineRanges.z ? smoothstep(uOutlineRanges.x, uOutlineRanges.z, rawAlpha)
                        : 1.0 - smoothstep(uOutlineRanges.y, uOutlineRanges.w, rawAlpha);
                    color = lerp(color, uOutlineColor.rgb, ramp);
                    alpha = lerp(alpha, uOutlineColor.a, ramp);
                }

                float ApplyAlphaRemap(Varyings i, float alpha)
                {
                    alpha = alpha * uAlphaRemap.x + uAlphaRemap.y;
                    if (uBlendFrames > 0.5) alpha = saturate(alpha);
                    return uAlphaReference > 0.5 ? AlphaReference(i, alpha, i.color.a) : alpha * i.color.a;
                }

                float ApplyFeathering(Varyings i, float alpha)
                {
                    if (uFeathering < 0.5) return alpha;
                    float2 uv = ScreenUv(i.positionCS);
                    float rawDepth = SampleSceneDepth(uv);
                    float dist;
                    if (unity_OrthoParams.w < 0.5 && _VfxScreenSpace < 0.5)
                    {
                        float zS = LinearEyeDepth(rawDepth, _ZBufferParams) / _VfxMetersPerUnit;
                        float3 toFrag = i.fragPosition - _VfxCameraPosition.xyz;
                        float zF = dot(toFrag, _VfxCameraForward.xyz);
                        if (zF > 1e-4)
                        {
                            dist = abs(zS - zF) * (length(toFrag) / zF);
                        }
                        else
                        {
                            float ndcDepth = rawDepth;
                        #if !defined(UNITY_REVERSED_Z)
                            ndcDepth = ndcDepth * 2.0 - 1.0;
                        #endif
                            float3 scenePosition = UnityToSource(ComputeWorldSpacePosition(uv, ndcDepth, UNITY_MATRIX_I_VP));
                            dist = distance(i.fragPosition, scenePosition);
                        }
                    }
                    else
                    {
                        float ndcDepth = rawDepth;
                    #if !defined(UNITY_REVERSED_Z)
                        ndcDepth = ndcDepth * 2.0 - 1.0;
                    #endif
                        float3 scenePosition = UnityToSource(ComputeWorldSpacePosition(uv, ndcDepth, UNITY_MATRIX_I_VP));
                        dist = distance(i.fragPosition, scenePosition);
                    }
                    float spread = 1.0 - alpha, halfWidening = 1.0;
                    if (uBlendFrames < 0.5) { spread += length(i.cardUvWeight.xy * 2.0 - 1.0); halfWidening = 0.5; }
                    float offset = spread * (uFeatheringRange.y * uFeatheringFilter * halfWidening);
                    float pastMin = dist - offset - uFeatheringRange.x;
                    float range = uFeatheringRange.y - uFeatheringRange.x;
                    return alpha * (range != 0.0 ? saturate(pastMin / range) : float(pastMin > 0.0));
                }
            #endif

            float4 Modulate2xOutput(Varyings i, float3 color, float alpha)
            {
                float3 c = lerp(0.5, lerp(0.5, color * uOverbrightFactor, i.color.rgb), alpha);
                return float4(saturate(c), alpha);
            }

            float3 ShadeColor(float3 color)
            {
                float3 litColor = color * uSelfIllumAmount;
                // VRF's light without a map: ambient 1, no sun, per particle or per pixel alike.
                if (uDiffuseAmount != 0.0) litColor += color * 1.0 * uDiffuseAmount;
                float3 shaded = uOverbrightFactor * litColor;
                shaded *= uAddSelfAmount;
                if (uSaturateColor > 0.5) shaded = saturate(shaded);
                return shaded;
            }

            float4 BlendedOutput(float3 color, float alpha, float blendAlphaFactor)
            {
                if (uUnsignedBlendAlpha > 0.5) return float4(color * lerp(alpha, 1.0, saturate(-blendAlphaFactor)), alpha * abs(blendAlphaFactor));
                return float4(color * alpha, alpha * blendAlphaFactor);
            }

            #if defined(SIMPLE_CARD)
                float4 frag(Varyings i) : SV_Target
                {
                    float4 uvs = i.texCoords;
                    #if S_PARTICLE_INSTANCED != 1
                        uvs.xz /= i.uvWeight;
                    #endif
                    float4 layer0 = SampleFrames(0, uvs.xy, uvs.zw, max(i.frameBlendAndWeight.x, 0.0));
                    float4 composite = FoldLayer(1.0, layer0, 0, i.frameBlendAndWeight.y);
                    float alpha = composite.a * uAlphaRemap.x + uAlphaRemap.y;
                    if (uBlendFrames > 0.5) alpha = saturate(alpha);
                    alpha *= i.color.a;
                    int mode = clamp(I(uBlendMode), 0, 6);
                    float blendAlphaFactor = OUTPUT_BLEND_MODE_ALPHA_FACTOR[mode];
                    if ((blendAlphaFactor >= 0.0 || uUnsignedBlendAlpha < 0.5) && alpha <= 0.001) discard;
                    float3 finalColor = i.color.rgb * composite.rgb;
                    finalColor = lerp(finalColor, GetLuma(finalColor), uDesaturation);
                    if (mode == BLEND_MODE_MOD2X) return Modulate2xOutput(i, finalColor, alpha);
                    finalColor = ShadeColor(finalColor);
                    return BlendedOutput(finalColor, alpha, blendAlphaFactor);
                }
            #else
                float4 frag(Varyings i) : SV_Target
                {
                    float4 composite = CompositeLayers(i);
                    float rawAlpha = composite.a;
                    float alpha = rawAlpha;
                    if (uAlphaReference < 0.5 && uEdgeSoftness.x < uEdgeSoftness.y) alpha = smoothstep(uEdgeSoftness.x, uEdgeSoftness.y, rawAlpha);
                    int mode = clamp(I(uBlendMode), 0, 6);
                    float blendAlphaFactor = OUTPUT_BLEND_MODE_ALPHA_FACTOR[mode];
                    float3 finalColor;
                    if (uOutline < 0.5)
                    {
                        alpha = ApplyAlphaRemap(i, alpha);
                        if ((blendAlphaFactor >= 0.0 || uUnsignedBlendAlpha < 0.5) && alpha <= ((uRefract > 0.5 && uRefractSolid > 0.5) ? 1e-5 : 0.001)) discard;
                        float3 cardColor = uRefract > 0.5 ? SampleRefraction(i.positionCS, composite) : composite.rgb;
                        finalColor = i.color.rgb * cardColor;
                        if (any(uHsvShift.xyz != float3(0.0, 1.0, 1.0))) finalColor = ApplyHsvShift(finalColor);
                        finalColor = lerp(finalColor, GetLuma(finalColor), uDesaturation);
                    }
                    else
                    {
                        float3 cardColor = uRefract > 0.5 ? SampleRefraction(i.positionCS, composite) : composite.rgb;
                        finalColor = i.color.rgb * cardColor;
                        if (any(uHsvShift.xyz != float3(0.0, 1.0, 1.0))) finalColor = ApplyHsvShift(finalColor);
                        ApplyOutline(rawAlpha, finalColor, alpha);
                        finalColor = lerp(finalColor, GetLuma(finalColor), uDesaturation);
                        alpha = ApplyAlphaRemap(i, alpha);
                    }
                    alpha = ApplyFeathering(i, alpha);
                    if (uRefract > 0.5 && uRefractSolid > 0.5) alpha = saturate(alpha * 128.0);
                    if (mode == BLEND_MODE_MOD2X) return Modulate2xOutput(i, finalColor, alpha);
                    finalColor = ShadeColor(finalColor);
                    return BlendedOutput(finalColor, alpha, blendAlphaFactor);
                }
            #endif
            ENDHLSL
        }
    }
}
