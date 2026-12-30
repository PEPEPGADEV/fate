// Translucent hero shader sharing FbtHeroLighting.hlsl with Fbt/HeroLit (matching opaque heroes
// 1-to-1 across day/sunset/night/dawn with zero brightness or tint jump at alpha 1->0.99).
// Rendered by HoverOutlineRenderFeature's TranslucentHeroPass right after RenderTransparents (water,
// skybox, selection rings) and before VfxRenderFeature: Pass 0 (FbtHeroDepthPrepass) writes whole-unit
// depth for all translucent geosets first, then Pass 1 (FbtHeroTranslucent) shades the outer silhouette
// once per pixel with zero internal X-ray overlap and optional optical-cloak stealth Fresnel (_Stealth).
Shader "Fbt/HeroTranslucent"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _MaskMap ("Hero Mask", 2D) = "white" {}
        _Metallic ("Metallic Override", Float) = -1.0
        _Smoothness ("Smoothness Override", Float) = -1.0
        _SurfaceProfile ("Surface Profile", Float) = 0.0
        _RimScale ("Rim Scale", Range(0, 2)) = 1.0
        _ShadowWarmth ("Shadow Warmth", Range(-1, 1)) = 0.0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Stealth ("Stealth", Range(0, 1)) = 0
        _Chameleon ("Chameleon", Range(0, 1)) = 0
        _Corruption ("Corruption", Range(0, 1)) = 0
        _ChromaticSever ("Chromatic Sever (x=Cuts y=HueMask z=Flash w=Void)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        // Pass 0: Whole-unit depth pre-pass matching Pass 1 vertex transform & cull mode bit-for-bit.
        Pass
        {
            Name "HeroTranslucentDepth"
            Tags { "LightMode" = "FbtHeroDepthPrepass" }
            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
            CBUFFER_END

            struct AttributesDepth
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsDepth VertDepth(AttributesDepth input)
            {
                VaryingsDepth output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetVertexPositionInputs(input.positionOS.xyz).positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 FragDepth(VaryingsDepth input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }

        // Pass 1: Single-layer PBR translucency + optional optical-cloak stealth shading.
        Pass
        {
            Name "HeroTranslucentForward"
            Tags { "LightMode" = "FbtHeroTranslucent" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_local_fragment _ _HERO_MASKMAP
            #include "FbtHeroLighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            #ifdef _HERO_MASKMAP
                TEXTURE2D(_MaskMap);
                SAMPLER(sampler_MaskMap);
            #endif
            TEXTURE2D_X(_FbtChameleonBgTex);
            SAMPLER(sampler_FbtChameleonBgTex);
            float4 _FbtChameleonBgScale;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float, _Alpha)
                UNITY_DEFINE_INSTANCED_PROP(float, _Stealth)
                UNITY_DEFINE_INSTANCED_PROP(float, _Chameleon)
                UNITY_DEFINE_INSTANCED_PROP(float, _Corruption)
                UNITY_DEFINE_INSTANCED_PROP(float4, _ChromaticSever)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float2 uv2 : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                float3 posWS = pos.positionWS;
                FbtApplyHeroDelusionVertex(posWS);
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.uv2 = input.uv2;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                #ifdef _ALPHATEST_ON
                    clip(baseSample.a * _BaseColor.a - _Cutoff);
                #endif
                half3 baseRgb = baseSample.rgb * _BaseColor.rgb;
                half3 tint = (half3)UNITY_ACCESS_INSTANCED_PROP(Props, _Tint).rgb;
                half alpha = (half)saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _Alpha));
                half stealth = (half)saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _Stealth));
                half chameleon = (half)saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _Chameleon));
                half corruption = (half)saturate(UNITY_ACCESS_INSTANCED_PROP(Props, _Corruption));
                half4 chromaticSever = (half4)UNITY_ACCESS_INSTANCED_PROP(Props, _ChromaticSever);
                float3 sidedNormal = IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS);

                half3 albedo = baseRgb * tint;
                float3 normalWS = NormalizeNormalPerPixel(sidedNormal);
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 bakedGI = SampleSH(normalWS);

                bool pureEnemyChameleon = (chameleon > 0.99h) && (stealth < 0.01h);
                half3 baseLitRgb = half3(0.0h, 0.0h, 0.0h);
                half fogCoord = 0.0h;
                if (pureEnemyChameleon)
                {
                    // Pure enemy Chameleon cloak only uses hero luminance for +-2% ambient relief; skip full PBR & shadows.
                    Light mainLight = GetMainLight();
                    half3 nHalf = (half3)normalWS;
                    baseLitRgb = albedo * (bakedGI + LightingLambert(mainLight.color, mainLight.direction, nHalf));
                }
                else
                {
                    half metallic = _Metallic;
                    half smoothness = _Smoothness;
                    half rimScale = _RimScale;
                    half selfIllum = 0.0h;
                    #ifdef _HERO_MASKMAP
                        half4 maskSample = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv);
                        metallic = maskSample.r;
                        smoothness = maskSample.g;
                        rimScale *= maskSample.b;
                        selfIllum = maskSample.a;
                    #endif

                    FbtHeroSurfaceParams surf;
                    surf.albedo = albedo;
                    surf.emission = albedo * selfIllum;
                    surf.metallic = metallic;
                    surf.smoothness = smoothness;
                    surf.rimScale = rimScale;
                    surf.surfaceProfile = _SurfaceProfile;
                    surf.shadowWarmth = _ShadowWarmth;
                    surf.bakedOcclusion = (half)input.uv2.x;
                    surf.bakedHeight = (half)input.uv2.y;
                    surf.corruption = corruption;
                    surf.chromaticSever = chromaticSever;

                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    baseLitRgb = FbtEvaluateHeroLighting(
                        input.positionWS, normalWS, viewDirectionWS, screenUV, shadowCoord, bakedGI, surf);
                    fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                }

                half3 outRgb = baseLitRgb;
                if (chameleon > 0.001h)
                {
                    half ndv = saturate(dot(normalWS, viewDirectionWS));
                    half fresnel = 1.0h - ndv;
                    half rimSharp = pow(fresnel, 3.6h);
                    half rimSoft = pow(fresnel, 2.0h);
                    // When _Chameleon is active, _Stealth carries the friendly/owner readability hint
                    // (0 for enemies = near-seamless environmental blend; 1 for owner/ally = soft trackable contour).
                    half ownerHint = stealth;

                    float3 normalVS = TransformWorldToViewDir(normalWS, true);
                    #if UNITY_UV_STARTS_AT_TOP
                        normalVS.y = -normalVS.y;
                    #endif
                    float2 bgScale = _FbtChameleonBgScale.x > 0.001 ? _FbtChameleonBgScale.xy : float2(1.0, 1.0);
                    float wave = 0.90 + 0.10 * sin(input.positionWS.y * 8.5 - _Time.y * 1.9 + input.positionWS.x * 2.0);

                    // Enemy view: pure glass-like optical refraction + delicate bright Fresnel rim (~3.5-5.5 px at 1080p)
                    // with zero dark-albedo darkening so dark heroes never leave a gray shadow silhouette on sunlit tiles.
                    float refractScale = lerp(0.0034, 0.0044, ownerHint);
                    float refractEdge = lerp(0.0052, 0.0058, ownerHint);
                    float edgeFactor = lerp(sqrt(fresnel), 1.0, ownerHint * 0.65);
                    float2 refractOff = normalVS.xy * (refractScale + refractEdge * fresnel) * edgeFactor * wave;

                    float2 uvMax = max(float2(0.004, 0.004), bgScale - 0.002);
                    float2 baseUV = clamp(screenUV * bgScale, 0.002, uvMax);
                    float2 offUV = refractOff * bgScale;
                    float disp = lerp(0.028, 0.058, ownerHint);

                    half3 refractedBg;
                    if (disp > 0.001)
                    {
                        float2 uvR = clamp(baseUV + offUV * (1.0 + disp), 0.002, uvMax);
                        float2 uvG = clamp(baseUV + offUV,                0.002, uvMax);
                        float2 uvB = clamp(baseUV + offUV * (1.0 - disp), 0.002, uvMax);
                        refractedBg = half3(
                            (half)SAMPLE_TEXTURE2D_X_LOD(_FbtChameleonBgTex, sampler_FbtChameleonBgTex, uvR, 0).r,
                            (half)SAMPLE_TEXTURE2D_X_LOD(_FbtChameleonBgTex, sampler_FbtChameleonBgTex, uvG, 0).g,
                            (half)SAMPLE_TEXTURE2D_X_LOD(_FbtChameleonBgTex, sampler_FbtChameleonBgTex, uvB, 0).b);
                    }
                    else
                    {
                        refractedBg = (half3)SAMPLE_TEXTURE2D_X_LOD(_FbtChameleonBgTex, sampler_FbtChameleonBgTex,
                            clamp(baseUV + offUV, 0.002, uvMax), 0).rgb;
                    }

                    half3 envPigment = (half3)SAMPLE_TEXTURE2D_X_LOD(_FbtChameleonBgTex, sampler_FbtChameleonBgTex, baseUV, 0).rgb;
                    half heroLuma = dot(baseLitRgb, half3(0.299h, 0.587h, 0.114h));
                    half envLuma = dot(envPigment, half3(0.299h, 0.587h, 0.114h));
                    // Bright daylight scenes reveal slightly more optical shimmer than dark night shadows
                    // so stealth is naturally stronger at night, never glowing in the dark.
                    half dayFactor = saturate(envLuma * 2.2h);

                    // Neutral normal-based relief centered around 1.0 (no gray shadow blob over bright day tiles).
                    half enemyShadeLo = lerp(0.985h, 0.945h, dayFactor);
                    half enemyShadeHi = lerp(1.020h, 1.085h, dayFactor);
                    half shadeLo = lerp(enemyShadeLo, 0.88h, ownerHint);
                    half shadeHi = lerp(enemyShadeHi, 1.13h, ownerHint);
                    half formShade = lerp(shadeLo, shadeHi, saturate(ndv * 0.72h + heroLuma * 0.35h));
                    half3 adaptedSkin = envPigment * formShade;

                    half skinMix = lerp(0.14h, 0.24h, ownerHint) + lerp(0.08h, 0.14h, ownerHint) * rimSoft;
                    half3 cloakRgb = lerp(refractedBg, adaptedSkin, skinMix);

                    // Owner gets a faint cloth hint; enemies see pure refracted environment + ambient-scaled Fresnel shimmer only.
                    half3 ownerCloth = lerp(heroLuma.xxx * envPigment * 1.25h, baseLitRgb, 0.22h);
                    cloakRgb = lerp(cloakRgb, ownerCloth, 0.08h * ownerHint);

                    // Enemy edge glint scales strictly with scene luminance (virtually zero additive glow in night shadows,
                    // crisp glass-like edge glint under daylight).
                    half3 envEdge = envPigment * 1.35h + half3(0.006h, 0.008h, 0.010h) + half3(0.15h, 0.16h, 0.17h) * dayFactor;
                    half3 ownerEdge = lerp(envPigment * 1.32h + half3(0.10h, 0.16h, 0.15h), half3(0.76h, 0.94h, 0.90h), 0.42h);
                    half3 edgeGlint = lerp(envEdge, ownerEdge, ownerHint);
                    half enemyEdgeSharp = lerp(0.07h, 0.24h, dayFactor);
                    half enemyEdgeSoft = lerp(0.006h, 0.028h, dayFactor);
                    half edgeStrength = lerp(enemyEdgeSharp, 0.28h, ownerHint) * rimSharp + lerp(enemyEdgeSoft, 0.045h, ownerHint) * rimSoft;
                    cloakRgb += edgeGlint * (edgeStrength * (half)wave);

                    if (pureEnemyChameleon)
                    {
                        outRgb = cloakRgb;
                        alpha = 1.0h;
                    }
                    else
                    {
                        half3 foggedBase = MixFog(baseLitRgb, fogCoord);
                        outRgb = lerp(foggedBase, cloakRgb, chameleon);
                        // Full opacity on the composited refracted scene prevents double-image ghosts of the background.
                        alpha = lerp(alpha, 1.0h, chameleon);
                    }
                }
                else if (stealth > 0.001h)
                {
                    half ndv = saturate(dot(normalWS, viewDirectionWS));
                    half fresnel = 1.0h - ndv;
                    half rimSharp = pow(fresnel, 3.8h);
                    half rimSoft = pow(fresnel, 2.0h);

                    // Keep real PBR texture/folds readable while shifting into a sleek cool-silver optical cloak.
                    half luma = dot(baseLitRgb, half3(0.299h, 0.587h, 0.114h));
                    half3 cloakBody = lerp(baseLitRgb, luma.xxx, 0.34h);
                    cloakBody = cloakBody * half3(0.76h, 0.88h, 1.08h) + half3(0.008h, 0.016h, 0.030h);

                    // Subtle upward optical-camo shimmer wave along world height so stealth feels alive.
                    half wave = (half)(0.86 + 0.14 * sin(input.positionWS.y * 9.5 - _Time.y * 3.0));
                    half3 rimLight = half3(0.62h, 0.86h, 1.12h) * ((rimSharp * 0.42h + rimSoft * 0.06h) * wave);

                    outRgb = MixFog(lerp(baseLitRgb, cloakBody + rimLight, stealth), fogCoord);
                    // Keep pleated cloth folds uniformly translucent with the upper torso while preserving a clean rim.
                    alpha = lerp(alpha, saturate(alpha + 0.24h * rimSharp + 0.05h * rimSoft), stealth);
                }
                else
                {
                    outRgb = MixFog(baseLitRgb, fogCoord);
                }
                return half4(outRgb, alpha);
            }
            ENDHLSL
        }

        // Pass 2: Standard URP shadow caster (enabled selectively via renderer.shadowCastingMode, e.g. Chameleon camouflage).
        Pass
        {
            Name "HeroTranslucentShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            float3 _LightDirection;
            float3 _LightPosition;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
            CBUFFER_END

            struct AttributesShadow
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsShadow
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsShadow VertShadow(AttributesShadow input)
            {
                VaryingsShadow output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 FragShadow(VaryingsShadow input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
