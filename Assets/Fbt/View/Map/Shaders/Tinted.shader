Shader "Fbt/Map/Tinted"
{
    Properties
    {
        _AlbedoTex ("Albedo Texture", 2D) = "white" {}
        _TintMask ("Tint Mask", 2D) = "black" {}
        _ObjectTint ("Object Tint", Color) = (1, 1, 1, 1)
        _ConstantTint ("Constant Tint", Color) = (1, 1, 1, 1)
        _AlphaCutoff ("Alpha Cutoff", Float) = 0.0
        _FadeAlpha ("Fade Alpha", Range(0, 1)) = 1.0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ _ALPHATEST_ON
            #pragma multi_compile_local _ _FBT_DITHER_FADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_AlbedoTex); SAMPLER(sampler_AlbedoTex);
            TEXTURE2D(_TintMask); SAMPLER(sampler_TintMask);

            CBUFFER_START(UnityPerMaterial)
                half4 _ObjectTint;
                half4 _ConstantTint;
                float _AlphaCutoff;
                float _FadeAlpha;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                FbtApplyBuildingMadnessWarp(posWS);
                FbtApplyBuildingAngraDevour(posWS, 1.0);
                FbtApplyDelusionBuildingWarp(posWS, 1.0);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(_FBT_DITHER_FADE)
                FbtDitherFadeClip(i.positionCS.xy, _FadeAlpha);
                #endif
                half4 color = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, i.uv);
                #if defined(_ALPHATEST_ON)
                clip(color.a - (half)_AlphaCutoff);
                #endif
                half strength = SAMPLE_TEXTURE2D(_TintMask, sampler_TintMask, i.uv).g;
                half3 albedo = color.rgb * lerp(half3(1.0h, 1.0h, 1.0h), _ObjectTint.rgb, strength) * _ConstantTint.rgb;
                float winter = _FbtWinterAmount;
                if (winter > 0.001)
                {
                    // Evergreen planter bushes: deep cold winter spruce with a crisp white snow cap on top.
                    float3 nW = normalize(i.normalWS);
                    float drift = FbtWinterFbm(i.positionWS.xz * 1.4);
                    half3 winterBush = half3(0.075h, 0.145h, 0.165h) * (half)(0.75 + 0.55 * dot(albedo, half3(0.3h, 0.6h, 0.1h)));
                    float snowCap = smoothstep(0.18, 0.66, nW.y + (drift - 0.45) * 0.35);
                    winterBush = lerp(winterBush, half3(0.62h, 0.71h, 0.83h), (half)(snowCap * 0.92));
                    albedo = lerp(albedo, winterBush, (half)winter);
                }
                return FbtLitMatte(i.positionWS, i.normalWS, i.positionCS, albedo, half3(0.0h, 0.0h, 0.0h), i.fogFactor, 1.0);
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
            #pragma shader_feature_local _ _ALPHATEST_ON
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
            float FbtMapTimeShadowTinted() { return _FbtMapTimeActive > 0.5 ? _FbtMapTime : _Time.y; }
            float FbtDelusionHash21Tinted(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float FbtDelusionNoise2DTinted(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(FbtDelusionHash21Tinted(i), FbtDelusionHash21Tinted(i + float2(1.0, 0.0)), f.x),
                    lerp(FbtDelusionHash21Tinted(i + float2(0.0, 1.0)), FbtDelusionHash21Tinted(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }
            void FbtApplyDelusionBuildingWarpShadowTinted(inout float3 posWS)
            {
                float decay = saturate(_FbtDelusionWorldParams.x);
                if (decay <= 0.001) return;
                float dSmooth = decay * decay * (3.0 - 2.0 * decay);
                float distXZ = length(posWS.xz - _FbtDelusionWorldOrigin.xz);
                float jitter = (FbtDelusionNoise2DTinted(posWS.xz * 0.095) - 0.5) * 4.4;
                float safeRadius = lerp(16.5, -3.5, dSmooth);
                float wave = smoothstep(safeRadius - 5.0, safeRadius + 6.5, distXZ + jitter);
                float local = saturate(max(wave * dSmooth, dSmooth * dSmooth * 0.95));
                if (local <= 0.001) return;
                float t = _FbtDelusionWorldParams.y;
                float blockTiming = FbtDelusionNoise2DTinted(posWS.xz * 0.055 + float2(2.3, 5.7));
                float blockDepth  = FbtDelusionNoise2DTinted(posWS.xz * 0.050 + float2(11.4, 3.1));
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
            void FbtApplyBuildingAngraDevourShadowTinted(inout float3 posWS)
            {
                if (_FbtAngraDevourParams.x <= 0.001) return;
                float2 d = posWS.xz - _FbtAngraDevourOrigin.xz;
                float jitter = sin(posWS.x * 0.11 + posWS.z * 0.09) * 2.4 + cos(posWS.x * 0.07 - posWS.z * 0.13) * 1.8;
                float dev = saturate((_FbtAngraDevourOrigin.w + jitter - length(d)) / 14.0) * _FbtAngraDevourParams.x;
                if (dev <= 0.001) return;
                float upperMask = smoothstep(0.85, 6.2, posWS.y);
                float sinkT = smoothstep(0.24, 1.0, dev);
                sinkT = sinkT * sinkT * (3.0 - 2.0 * sinkT);
                posWS.y -= sinkT * _FbtAngraDevourParams.z * upperMask;
            }
            void FbtApplyBuildingMadnessWarpShadowTinted(inout float3 posWS)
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
                float t = FbtMapTimeShadowTinted();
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
            TEXTURE2D(_AlbedoTex); SAMPLER(sampler_AlbedoTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _ObjectTint;
                half4 _ConstantTint;
                float _AlphaCutoff;
                float _FadeAlpha;
            CBUFFER_END
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                FbtApplyBuildingMadnessWarpShadowTinted(posWS);
                FbtApplyBuildingAngraDevourShadowTinted(posWS);
                FbtApplyDelusionBuildingWarpShadowTinted(posWS);
                float3 nrmWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - posWS);
                #else
                    float3 dir = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, dir));
                o.uv = v.uv;
                return o;
            }
            half4 ShadowFrag(Varyings i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, i.uv).a - (half)_AlphaCutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
