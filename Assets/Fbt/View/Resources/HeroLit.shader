// Unified stylized MOBA / anime hero shader (LoL + FGO Arcade + Dota mask support):
// - Half-Lambert soft-band shading with rich warm/cool shadows (never muddy flat grey faces)
// - Auto surface profiles (Cloth, Skin/Face, Hair, Leather/Dark, Metal/Weapon, Eye/Accent)
// - Night-aware Fresnel rim light + procedural weapon/metal reflection + anime hair ribbon sheen
// - Optional normal map (_BumpMap) and 4-channel hero mask (_MaskMap: R=Metallic, G=Smoothness, B=RimMask, A=SelfIllum)
// - Supports both single-sided (_Cull=2) and two-sided (_Cull=0) with VFACE normal flipping
// - Writes Stencil bit 5 (Ref 32, WriteMask 32) for zero-crack screen-space Character Inking
Shader "Fbt/HeroLit"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1.0
        _MaskMap ("Hero Mask (R=Met G=Smooth B=Rim A=SelfIllum)", 2D) = "white" {}
        _MetallicGlossMap ("Metallic Gloss Map", 2D) = "white" {}
        _Metallic ("Metallic Override (-1 = Profile)", Float) = -1.0
        _Smoothness ("Smoothness Override (-1 = Profile)", Float) = -1.0
        _SurfaceProfile ("Surface Profile (0=Cloth 1=Skin 2=Hair 3=Leather 4=Metal 5=Eye)", Float) = 0.0
        _RimScale ("Rim Scale", Range(0, 2)) = 1.0
        _ShadowWarmth ("Shadow Warmth", Range(-1, 1)) = 0.0
        _Corruption ("Corruption", Range(0, 1)) = 0.0
        _ChromaticSever ("Chromatic Sever (x=Cuts y=HueMask z=Flash w=Void)", Vector) = (0, 0, 0, 0)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _AlphaClip ("Alpha Clip", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 0)
        [HideInInspector] _EmissionUVRect ("Emission UV Rect", Vector) = (0, 0, 0, 0)
        [HideInInspector] _EmissionMap ("Emission Map", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Stencil
            {
                Ref 32
                WriteMask 32
                Comp Always
                Pass Replace
            }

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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _HERO_MASKMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _EMISSION
            #include "FbtHeroLighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            #ifdef _NORMALMAP
                TEXTURE2D(_BumpMap);
                SAMPLER(sampler_BumpMap);
            #endif
            #ifdef _HERO_MASKMAP
                TEXTURE2D(_MaskMap);
                SAMPLER(sampler_MaskMap);
            #endif
            #ifdef _METALLICSPECGLOSSMAP
                TEXTURE2D(_MetallicGlossMap);
                SAMPLER(sampler_MetallicGlossMap);
            #endif
            #ifdef _EMISSION
                TEXTURE2D(_EmissionMap);
                SAMPLER(sampler_EmissionMap);
            #endif

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Corruption;
                half4 _ChromaticSever;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
                half4 _EmissionColor;
                float4 _EmissionUVRect;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #ifdef _NORMALMAP
                    float4 tangentOS : TANGENT;
                #endif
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
                #ifdef _NORMALMAP
                    float4 tangentWS : TEXCOORD5;
                #endif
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
                #ifdef _NORMALMAP
                    float sign = input.tangentOS.w * GetOddNegativeScale();
                    output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), sign);
                #endif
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

                float3 nWS = NormalizeNormalPerPixel(IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS));
                #ifdef _NORMALMAP
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                    float3 tWS = SafeNormalize(input.tangentWS.xyz);
                    float3 bWS = cross(nWS, tWS) * input.tangentWS.w;
                    nWS = NormalizeNormalPerPixel(tWS * nTS.x + bWS * nTS.y + nWS * nTS.z);
                #endif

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
                #elif defined(_METALLICSPECGLOSSMAP)
                    half4 mgSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv);
                    metallic = mgSample.r;
                    smoothness = mgSample.a;
                #endif

                half3 emission = baseRgb * selfIllum;
                #ifdef _EMISSION
                    emission += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
                #endif
                #ifdef _ALPHATEST_ON
                    bool inRect = all(input.uv >= _EmissionUVRect.xy) && all(input.uv < _EmissionUVRect.zw);
                    if (inRect) emission += _EmissionColor.rgb;
                #endif

                FbtHeroSurfaceParams surf;
                surf.albedo = baseRgb;
                surf.emission = emission;
                surf.metallic = metallic;
                surf.smoothness = smoothness;
                surf.rimScale = rimScale;
                surf.surfaceProfile = _SurfaceProfile;
                surf.shadowWarmth = _ShadowWarmth;
                surf.bakedOcclusion = (half)input.uv2.x;
                surf.bakedHeight = (half)input.uv2.y;
                surf.corruption = _Corruption;
                surf.chromaticSever = _ChromaticSever;

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                half3 bakedGI = SampleSH(nWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half3 rgb = FbtEvaluateHeroLighting(
                    input.positionWS, nWS, viewDirWS, screenUV, shadowCoord, bakedGI, surf);
                float fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                rgb = MixFog(rgb, fogCoord);
                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Corruption;
                half4 _ChromaticSever;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
                half4 _EmissionColor;
                float4 _EmissionUVRect;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Corruption;
                half4 _ChromaticSever;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
                half4 _EmissionColor;
                float4 _EmissionUVRect;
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
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half FragDepth(VaryingsDepth input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDN
            #pragma fragment FragDN
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Corruption;
                half4 _ChromaticSever;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
                half4 _EmissionColor;
                float4 _EmissionUVRect;
            CBUFFER_END

            struct AttributesDN
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDN
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsDN VertDN(AttributesDN input)
            {
                VaryingsDN output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 FragDN(VaryingsDN input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                float3 n = IS_FRONT_VFACE(frontFace, input.normalWS, -input.normalWS);
                return half4(NormalizeNormalPerPixel(n), 0.0h);
            }
            ENDHLSL
        }

        // Visible silhouette mask pass drawn by HoverOutlineRenderFeature for 1 px outer LoL Character Inking.
        Pass
        {
            Name "HeroSilhouetteMask"
            Tags { "LightMode" = "FbtHeroMask" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertMask
            #pragma fragment FragMask
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _SurfaceProfile;
                half _RimScale;
                half _ShadowWarmth;
                half _Corruption;
                half4 _ChromaticSever;
                half _Cutoff;
                float _AlphaClip;
                float _Cull;
                half4 _EmissionColor;
                float4 _EmissionUVRect;
            CBUFFER_END

            struct AttributesMask
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsMask
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsMask VertMask(AttributesMask input)
            {
                VaryingsMask output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 FragMask(VaryingsMask input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return half4(1.0h, 0.0h, 0.0h, 1.0h);
            }
            ENDHLSL
        }
    }
}
