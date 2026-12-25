Shader "Fbt/Map/FuyukiRiver"
{
    Properties
    {
        _NoiseSoft ("Noise Soft", 2D) = "gray" {}
        _NoiseFine ("Noise Fine", 2D) = "gray" {}
        _Shallow ("Shallow Color", Color) = (0.45, 0.75, 0.74, 1)
        _Deep ("Deep Color", Color) = (0.2, 0.52, 0.6, 1)
        _LineColor ("Line Color", Color) = (0.86, 0.97, 0.98, 1)
        _FoamColor ("Foam Color", Color) = (0.95, 0.99, 1.0, 1)
        _Flow ("Flow (Fuyuki m/s)", Vector) = (0.0, -0.45, 0, 0)
        _DepthRange ("Depth Range", Float) = 0.55
        _FoamWidth ("Foam Width", Float) = 0.11
        _Opacity ("Opacity", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "FbtMapCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseSoft); SAMPLER(sampler_NoiseSoft);
            TEXTURE2D(_NoiseFine); SAMPLER(sampler_NoiseFine);

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _LineColor, _FoamColor;
                float2 _Flow;
                float _DepthRange, _FoamWidth, _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 worldXZ : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.worldXZ = UnityPosToFuyukiXZ(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Threads(float2 p, float scale, float width, float2 drift)
            {
                float2 warp = float2(
                    SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, p * scale * 0.37 + drift * 0.3, 2.0).r,
                    SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, p * scale * 0.37 + float2(0.31, 0.67) - drift * 0.2, 2.0).r) - 0.5;
                float n = SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, p * scale + warp * 0.3 + drift, 2.0).r;
                float d = abs(n - 0.5);
                float aa = fwidth(n) * 1.2;
                return 1.0 - smoothstep(width, width + aa + 0.003, d);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye, surfEye;
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                    float dScene = 1.0 - rawDepth;
                    float dSurf = 1.0 - i.positionCS.z;
                    #else
                    float dScene = rawDepth;
                    float dSurf = i.positionCS.z;
                    #endif
                    sceneEye = lerp(_ProjectionParams.y, _ProjectionParams.z, dScene);
                    surfEye = lerp(_ProjectionParams.y, _ProjectionParams.z, dSurf);
                }
                else
                {
                    sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    surfEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                }
                float thickness = max(0.0, sceneEye - surfEye) * UNITY_TO_FUYUKI;

                float2 p = i.worldXZ;
                float t = FbtMapTime();
                float mad = _FbtMadnessParams.x;
                float eclipse = _FbtMadnessParams.z;
                float winter = _FbtWinterAmount;
                float revBlend = smoothstep(0.18, 0.65, mad);

                float2 flowRate = _Flow * lerp(1.0, 0.36, winter);
                float2 driftDown = flowRate * t;
                float broad = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, (p - driftDown * 0.5) / 34.0).r;
                float fine = SAMPLE_TEXTURE2D(_NoiseFine, sampler_NoiseFine, (p - driftDown) / 3.1).r;
                float ripple = Threads(p - driftDown, 1.0 / 30.0, 0.007, float2(0.0, t * 0.006));
                ripple = max(ripple, 0.75 * Threads(p - driftDown * 1.5 + float2(4.7, 1.3), 1.0 / 17.0, 0.006, float2(t * 0.008, 0.0)));
                float patches = SAMPLE_TEXTURE2D_LOD(_NoiseSoft, sampler_NoiseSoft, (p - driftDown * 0.8) / 21.0 + float2(0.13, 0.57), 1.0).r;
                ripple *= smoothstep(0.5, 0.64, patches);

                if (revBlend > 0.01)
                {
                    // On 3rd route (55+), the Fuyuki river slows and flows BACKWARDS upstream.
                    float2 driftUp = -flowRate * (t * 0.62);
                    float broadUp = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, (p - driftUp * 0.5) / 34.0).r;
                    float fineUp = SAMPLE_TEXTURE2D(_NoiseFine, sampler_NoiseFine, (p - driftUp) / 3.1).r;
                    float rippleUp = Threads(p - driftUp, 1.0 / 28.0, 0.008, float2(0.0, -t * 0.007));
                    rippleUp = max(rippleUp, 0.80 * Threads(p - driftUp * 1.4 + float2(4.7, 1.3), 1.0 / 16.0, 0.007, float2(-t * 0.009, 0.0)));
                    broad = lerp(broad, broadUp, revBlend);
                    fine = lerp(fine, fineUp, revBlend);
                    ripple = lerp(ripple, rippleUp, revBlend);
                }

                float depthShare = smoothstep(0.0, _DepthRange, thickness);
                half3 shallowCol = _Shallow.rgb;
                half3 deepCol = _Deep.rgb;
                half3 lineCol = _LineColor.rgb;
                half3 foamCol = _FoamColor.rgb;
                half3 waterEmission = half3(0.0h, 0.0h, 0.0h);
                float rippleVis = ripple;
                float winterIceMask = 0.0;
                if (winter > 0.001)
                {
                    // Freezing winter river: silky deep cobalt-slate central channel, clean frosted ice shelves
                    // clinging to both canal banks, and sparse large drifting ice plates (never noisy speckle).
                    shallowCol = lerp(shallowCol, half3(0.15h, 0.31h, 0.46h), (half)winter);
                    deepCol = lerp(deepCol, half3(0.048h, 0.135h, 0.255h), (half)winter);
                    lineCol = lerp(lineCol, half3(0.46h, 0.64h, 0.82h), (half)winter);
                    foamCol = lerp(foamCol, half3(0.66h, 0.77h, 0.89h), (half)winter);
                    rippleVis *= lerp(1.0, 0.58, winter);

                    // Continuous frosted shore-ice shelf along shallow canal walls.
                    float bankNoise = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, p / 13.5).r;
                    float shoreIce = 1.0 - smoothstep(0.12, 0.46, thickness + (bankNoise - 0.5) * 0.24 + (fine - 0.5) * 0.06);
                    // Sparse, cohesive drifting ice plates (~20% central channel coverage).
                    float floeField = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, (p - driftDown * 0.38) / 25.0 + float2(0.41, 0.19)).r;
                    float floeDetail = SAMPLE_TEXTURE2D(_NoiseSoft, sampler_NoiseSoft, (p - driftDown * 0.38) / 9.5 + float2(0.17, 0.63)).r;
                    float floes = smoothstep(0.65, 0.74, floeField * 0.72 + floeDetail * 0.28);
                    winterIceMask = saturate(max(shoreIce, floes * 0.90)) * winter;
                }
                if (mad > 0.01 || eclipse > 0.01)
                {
                    // Pitch-dark nocturnal obsidian mirror river flowing backwards upstream with sparse, delicate ruby current veins
                    // and cool moonlit reflections (keeping 85%+ deep liquid ink — never noisy red lava soup).
                    float darkWater = saturate(smoothstep(0.10, 0.68, mad) * 0.96 + eclipse * 0.65);
                    float bloodVeins = saturate(smoothstep(0.40, 0.92, mad) * 0.78 + eclipse * 0.95);
                    shallowCol = lerp(shallowCol, lerp(half3(0.016h, 0.028h, 0.056h), half3(0.022h, 0.012h, 0.032h), (half)bloodVeins), (half)darkWater);
                    deepCol = lerp(deepCol, lerp(half3(0.005h, 0.010h, 0.024h), half3(0.008h, 0.004h, 0.014h), (half)bloodVeins), (half)darkWater);
                    lineCol = lerp(lineCol, lerp(half3(0.18h, 0.28h, 0.48h), half3(0.32h, 0.024h, 0.056h), (half)bloodVeins), (half)darkWater);
                    foamCol = lerp(foamCol, lerp(half3(0.12h, 0.16h, 0.24h), half3(0.18h, 0.032h, 0.058h), (half)(bloodVeins * 0.65)), (half)(darkWater * 0.92));
                    float sparseMask = smoothstep(0.54, 0.86, broad);
                    rippleVis = lerp(ripple, ripple * sparseMask * 0.62, darkWater);
                    float sharpRipple = smoothstep(0.55, 0.95, ripple) * sparseMask;
                    float moonGlint = smoothstep(0.64, 0.94, broad) * smoothstep(0.50, 0.86, fine);
                    waterEmission = half3(0.28h, 0.012h, 0.036h) * (half)(sharpRipple * bloodVeins * 0.44)
                        + half3(0.050h, 0.082h, 0.155h) * (half)(moonGlint * darkWater * 0.42);
                }

                half3 color = lerp(shallowCol, deepCol, (half)(depthShare * (0.75 + 0.5 * broad)));
                color *= (half)(0.93 + 0.14 * smoothstep(0.3, 0.7, broad));

                float breath = 0.75 + 0.25 * sin(t * 1.3 + broad * 12.0);
                float edge = thickness / max(_FoamWidth * breath, 0.001);
                float foam = 1.0 - smoothstep(0.55, 1.0, edge + (fine - 0.5) * 0.9);
                float second = smoothstep(1.5, 1.9, edge) * (1.0 - smoothstep(2.1, 2.6, edge)) * smoothstep(0.5, 0.62, fine);
                foam = saturate(foam + 0.6 * second);

                color = lerp(color, lineCol, (half)(rippleVis * 0.58));
                color = lerp(color, foamCol, (half)foam);
                if (winterIceMask > 0.001)
                {
                    // Frosted translucent ice crust with bright crystalline snow-rim edges.
                    half3 iceCore = lerp(half3(0.42h, 0.58h, 0.74h), half3(0.64h, 0.74h, 0.85h), (half)(0.35 + 0.65 * fine));
                    float rimFrost = smoothstep(0.25, 0.75, winterIceMask) * (1.0 - smoothstep(0.75, 0.98, winterIceMask));
                    iceCore = lerp(iceCore, half3(0.76h, 0.84h, 0.92h), (half)(rimFrost * 0.55));
                    color = lerp(color, iceCore, (half)(winterIceMask * 0.92));
                }
                half alpha = lerp(lerp(0.72h, (half)_Opacity, (half)depthShare), 1.0h, (half)saturate(foam + winterIceMask * 0.75));

                float a = p.x * 2.3 + p.y * 0.7 + t * 1.1;
                float b = p.y * 2.9 - p.x * 0.5 - t * 1.4;
                float calm = (1.0 - smoothstep(0.6, 1.6, max(fwidth(a), fwidth(b)))) * (1.0 - winterIceMask * 0.88) * lerp(1.0, 0.26, winter);
                float3 waveWS = normalize(float3((cos(a) * 0.045 + (fine - 0.5) * 0.08) * calm, 1.0, -cos(b) * 0.045 * calm));
                half smoothness = (half)(1.0 - lerp(0.16, 0.6, foam));
                smoothness = lerp(smoothness, lerp(0.56h, 0.36h, (half)winterIceMask), (half)winter);

                return FbtLitPBR(i.positionCS, i.positionWS, waveWS, color, 0.0h, smoothness, waterEmission, alpha, i.fogFactor);
            }
            ENDHLSL
        }
    }
}
