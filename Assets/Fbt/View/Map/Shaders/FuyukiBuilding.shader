Shader "Fbt/Map/FuyukiBuilding"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.0
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionMap ("Emission Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1.0
        _FadeAlpha ("Fade Alpha", Range(0, 1)) = 1.0
        _WinterSnowScale ("Winter Snow Scale", Float) = 1.0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _VERTEX_PALETTE
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_local _ _EMISSION
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local _ _FBT_DITHER_FADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                float _Smoothness;
                float _Metallic;
                float _Cutoff;
                float _BumpScale;
                float _FadeAlpha;
                float _WinterSnowScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv0 : TEXCOORD0;
                #if defined(_VERTEX_PALETTE)
                float4 palAlbedoSmooth : TEXCOORD1;
                float4 palNightEm : TEXCOORD2;
                #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv0 : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                #if defined(_NORMALMAP)
                float4 tangentWS : TEXCOORD4;
                #endif
                #if defined(_VERTEX_PALETTE)
                half4 vAlbedoSmooth : TEXCOORD5;
                half4 vNightEm : TEXCOORD6;
                #endif
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                FbtApplyBuildingMadnessWarp(posWS);
                FbtApplyBuildingAngraDevour(posWS, _WinterSnowScale);
                FbtApplyDelusionBuildingWarp(posWS, _WinterSnowScale);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv0 = TRANSFORM_TEX(v.uv0, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                #if defined(_NORMALMAP)
                real sign = v.tangentOS.w * GetOddNegativeScale();
                o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), sign);
                #endif
                #if defined(_VERTEX_PALETTE)
                o.vAlbedoSmooth = (half4)v.palAlbedoSmooth;
                o.vNightEm = (half4)v.palNightEm;
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(_FBT_DITHER_FADE)
                FbtDitherFadeClip(i.positionCS.xy, _FadeAlpha);
                #endif

                half3 albedo;
                half smoothness;
                half metallic;
                half3 emission = half3(0.0h, 0.0h, 0.0h);

                #if defined(_VERTEX_PALETTE)
                albedo = i.vAlbedoSmooth.rgb;
                smoothness = i.vAlbedoSmooth.a;
                metallic = (half)_Metallic;
                half3 dayEm = i.vNightEm.rgb * i.vNightEm.a;
                emission = lerp(dayEm, i.vNightEm.rgb, (half)_MapNightShare);
                #else
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv0) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                clip(texCol.a - (half)_Cutoff);
                #endif
                albedo = texCol.rgb;
                smoothness = (half)_Smoothness;
                metallic = (half)_Metallic;
                #if defined(_EMISSION)
                emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv0).rgb * _EmissionColor.rgb;
                #endif
                #endif

                float3 nWS = i.normalWS;
                #if defined(_NORMALMAP)
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv0), _BumpScale);
                float3 bitangent = i.tangentWS.w * cross(i.normalWS.xyz, i.tangentWS.xyz);
                nWS = TransformTangentToWorld(nTS, half3x3(i.tangentWS.xyz, bitangent, i.normalWS.xyz));
                #endif

                FbtApplyWorldWinter(i.positionWS, normalize(nWS), _WinterSnowScale, albedo, smoothness, emission);

                float madWet = smoothstep(0.25, 0.85, _FbtMadnessParams.x);
                float devourWet = FbtAngraDevourFactor(i.positionWS);
                smoothness = max(smoothness, (half)max(0.34 * madWet, 0.58 * devourWet));
                return FbtLitPBR(i.positionCS, i.positionWS, nWS, albedo, metallic, smoothness, emission, 1.0h, i.fogFactor, FbtIsDelusionSinkable(_WinterSnowScale));
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float _FbtMapTime;
            float _FbtMapTimeActive;
            float4 _FbtMadnessParams;
            float4 _FbtMadnessHeroPos;
            float4 _FbtAngraDevourOrigin;
            float4 _FbtAngraDevourParams;
            float4 _FbtDelusionWorldParams;
            float4 _FbtDelusionWorldOrigin;
            float FbtMapTimeShadow() { return _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y; }
            float FbtDelusionHash21Shadow(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float FbtDelusionNoise2DShadow(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(FbtDelusionHash21Shadow(i), FbtDelusionHash21Shadow(i + float2(1.0, 0.0)), f.x),
                    lerp(FbtDelusionHash21Shadow(i + float2(0.0, 1.0)), FbtDelusionHash21Shadow(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }
            void FbtApplyDelusionBuildingWarpShadow(inout float3 posWS, float snowScale)
            {
                float decay = saturate(_FbtDelusionWorldParams.x);
                if (decay <= 0.001) return;
                if (!((snowScale >= 0.72 && snowScale < 1.45) || snowScale < 0.05)) return;
                float dSmooth = decay * decay * (3.0 - 2.0 * decay);
                float distXZ = length(posWS.xz - _FbtDelusionWorldOrigin.xz);
                float jitter = (FbtDelusionNoise2DShadow(posWS.xz * 0.095) - 0.5) * 4.4;
                float safeRadius = lerp(16.5, -3.5, dSmooth);
                float wave = smoothstep(safeRadius - 5.0, safeRadius + 6.5, distXZ + jitter);
                float local = saturate(max(wave * dSmooth, dSmooth * dSmooth * 0.95));
                if (local <= 0.001) return;
                float t = _FbtDelusionWorldParams.y;
                float blockTiming = FbtDelusionNoise2DShadow(posWS.xz * 0.055 + float2(2.3, 5.7));
                float blockDepth  = FbtDelusionNoise2DShadow(posWS.xz * 0.050 + float2(11.4, 3.1));
                float sinkStart   = lerp(0.16, 0.34, blockTiming);
                float sinkLin     = saturate((local - sinkStart) / max(1.0 - sinkStart, 0.05));
                float sinkT       = sinkLin > 1e-4 ? pow(sinkLin, 1.75) : 0.0;
                if (sinkT <= 0.0005) return;
                float tiltAngle = blockTiming * 6.28318 + blockDepth * 3.14159;
                float2 tiltDir  = float2(cos(tiltAngle), sin(tiltAngle));
                float aboveBase = clamp(posWS.y - _FbtDelusionWorldOrigin.y, 0.0, 14.0);
                float tiltAmt   = aboveBase * sinkT * lerp(0.045, 0.095, blockDepth);
                float activeShudder = smoothstep(0.02, 0.25, sinkT) * (1.0 - smoothstep(0.75, 1.0, sinkT) * 0.6);
                float shudder = sin(t * 26.0 + blockTiming * 35.0) * 0.028 * activeShudder;
                posWS.x += tiltDir.x * tiltAmt + shudder;
                posWS.z += tiltDir.y * tiltAmt - shudder;
                posWS.y -= sinkT * lerp(5.0, 8.8, blockDepth);
            }
            void FbtApplyBuildingAngraDevourShadow(inout float3 posWS, float snowScale)
            {
                if (_FbtAngraDevourParams.x <= 0.001 || snowScale < 0.72) return;
                float2 d = posWS.xz - _FbtAngraDevourOrigin.xz;
                float jitter = sin(posWS.x * 0.11 + posWS.z * 0.09) * 2.4 + cos(posWS.x * 0.07 - posWS.z * 0.13) * 1.8;
                float dev = saturate((_FbtAngraDevourOrigin.w + jitter - length(d)) / 14.0) * _FbtAngraDevourParams.x;
                if (dev <= 0.001) return;
                float upperMask = smoothstep(0.85, 6.2, posWS.y);
                float sinkT = smoothstep(0.24, 1.0, dev);
                sinkT = sinkT * sinkT * (3.0 - 2.0 * sinkT);
                posWS.y -= sinkT * _FbtAngraDevourParams.z * upperMask;
            }
            void FbtApplyBuildingMadnessWarpShadow(inout float3 posWS)
            {
                float mad = _FbtMadnessParams.x;
                if (mad <= 0.24) return;
                float leanStrength = smoothstep(0.24, 0.94, mad);
                float upperH = smoothstep(2.6, 12.2, posWS.y);
                float spireH = smoothstep(5.5, 17.0, posWS.y);
                float2 toHero = _FbtMadnessHeroPos.xz - posWS.xz;
                float distXZ = length(toHero);
                float ringMask = smoothstep(2.4, 6.8, distXZ) * (1.0 - smoothstep(44.0, 74.0, distXZ));
                float mask = leanStrength * upperH * ringMask;
                if (mask <= 0.001) return;
                float t = FbtMapTimeShadow();
                float2 dir = toHero / max(distXZ, 0.001);
                float2 perp = float2(-dir.y, dir.x);
                float cantA = sin(posWS.x * 0.16 + posWS.z * 0.11 + t * 0.42);
                float cantB = cos(posWS.x * 0.12 - posWS.z * 0.17 - t * 0.35);
                float breath = sin(t * 0.68 + posWS.x * 0.14 - posWS.z * 0.15);
                float highMad = smoothstep(0.48, 0.98, mad);
                float inwardLean = (1.02 + 0.46 * highMad) + 0.34 * breath;
                float sideTwist = (0.64 + 0.42 * highMad) * cantA + 0.30 * cantB;
                posWS.xz += dir * (mask * inwardLean) + perp * (mask * sideTwist);
                posWS.xz += float2(cantB, -cantA) * (leanStrength * spireH * ringMask * (0.42 + 0.36 * highMad));
                posWS.y += mask * (0.24 + 0.40 * highMad) * (0.45 + 0.55 * sin(t * 0.82 + distXZ * 0.22 + cantA));
            }

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                float _Smoothness;
                float _Metallic;
                float _Cutoff;
                float _BumpScale;
                float _FadeAlpha;
                float _WinterSnowScale;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #if defined(_ALPHATEST_ON)
                float2 uv0 : TEXCOORD0;
                #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                #if defined(_ALPHATEST_ON)
                float2 uv0 : TEXCOORD0;
                #endif
            };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                FbtApplyBuildingMadnessWarpShadow(posWS);
                FbtApplyBuildingAngraDevourShadow(posWS, _WinterSnowScale);
                FbtApplyDelusionBuildingWarpShadow(posWS, _WinterSnowScale);
                float3 nrmWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - posWS);
                #else
                float3 dir = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, dir));
                #if defined(_ALPHATEST_ON)
                o.uv0 = TRANSFORM_TEX(v.uv0, _BaseMap);
                #endif
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv0).a * _BaseColor.a - (half)_Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
