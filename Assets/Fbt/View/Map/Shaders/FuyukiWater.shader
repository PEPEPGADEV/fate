Shader "Fbt/Map/FuyukiWater"
{
    Properties
    {
        _Deep ("Deep Color", Color) = (0.2, 0.55, 0.62, 1)
        _Shallow ("Shallow Color", Color) = (0.55, 0.85, 0.86, 1)
        _Opacity ("Opacity", Float) = 0.84
        [Toggle] _Falling ("Falling Curtain", Float) = 0
        _Glow ("Night Glow", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "FbtMapCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow;
                float _Opacity, _Falling, _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 worldXZ : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.worldXZ = UnityPosToFuyukiXZ(o.positionWS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = FbtMapTime();
                float winter = _FbtWinterAmount;
                float mad = _FbtMadnessParams.x;
                float eclipse = _FbtMadnessParams.z;
                float bloodWater = saturate(smoothstep(0.38, 0.88, mad) * 0.80 + eclipse * 0.95);
                if (_Falling > 0.5)
                {
                    float wt = t * lerp(1.0, 0.18, winter);
                    float run = frac(i.uv.y * 1.8 + wt * 1.7 + sin(i.uv.x * 37.7) * 0.2);
                    float strands = 0.5 + 0.5 * sin(i.uv.x * 150.8 + sin(i.uv.y * 4.0 + wt) * 1.5);
                    float bright = smoothstep(0.55, 1.0, run) * (0.4 + 0.6 * strands);
                    half3 albedo = lerp(half3(0.7h, 0.88h, 0.92h), half3(1.0h, 1.0h, 1.0h), (half)bright);
                    half3 emission = half3(0.45h, 0.75h, 0.85h) * (half)(_Glow * (0.5 + bright));
                    if (winter > 0.001)
                    {
                        // Partially frozen crystalline icicle curtain on fountains.
                        half3 icicle = lerp(half3(0.56h, 0.72h, 0.88h), half3(0.84h, 0.92h, 0.99h), (half)saturate(0.35 + strands * 0.65));
                        albedo = lerp(albedo, icicle, (half)winter);
                        emission = lerp(emission, half3(0.38h, 0.62h, 0.86h) * (half)(_Glow * 0.7), (half)winter);
                    }
                    if (mad > 0.01 || eclipse > 0.01)
                    {
                        albedo = lerp(albedo, lerp(half3(0.28h, 0.30h, 0.35h), half3(0.52h, 0.05h, 0.08h), (half)bloodWater), (half)saturate(mad * 0.85 + eclipse));
                        emission = lerp(emission, half3(0.38h, 0.02h, 0.05h) * (half)(0.35 + bright * 0.65), (half)bloodWater);
                    }
                    half alpha = (half)lerp(0.38 + 0.5 * bright, 0.72 + 0.22 * strands, winter);
                    return FbtLitPBR(i.positionCS, i.positionWS, float3(0, 1, 0), albedo, 0.0h, 0.85h, emission, alpha, i.fogFactor);
                }
                else
                {
                    float2 p = i.worldXZ;
                    float wt = t * lerp(1.0, 0.14, winter);
                    float a = p.x * 3.1 + wt * 1.7;
                    float b = p.y * 2.7 - wt * 1.3 + p.x * 0.8;
                    float c = (p.x + p.y) * 5.3 + wt * 2.6;
                    float h = sin(a) * 0.5 + sin(b) * 0.5 + sin(c) * 0.25;
                    float2 grad = float2(cos(a) * 1.55 + cos(b) * 0.4 + cos(c) * 1.33, cos(b) * 1.35 + cos(c) * 1.33);
                    float3 nWS = normalize(float3(-grad.x * 0.05 * (1.0 - winter * 0.75), 1.0, grad.y * 0.05 * (1.0 - winter * 0.75)));
                    float sparkle = smoothstep(0.82, 1.0, h * 0.4 + 0.5);
                    half3 albedo = lerp(_Deep.rgb, _Shallow.rgb, (half)(0.35 + 0.25 * h)) + half3(sparkle * 0.25, sparkle * 0.25, sparkle * 0.25);
                    half3 emission = _Shallow.rgb * (half)(_Glow * 0.7);
                    if (winter > 0.001)
                    {
                        // Glazed frozen fountain ice with frosty fracture sheen.
                        float frost = FbtWinterFbm(i.positionWS.xz * 1.8);
                        half3 icePool = lerp(half3(0.30h, 0.48h, 0.68h), half3(0.66h, 0.78h, 0.90h), (half)saturate(frost * 0.72 + sparkle * 0.35));
                        albedo = lerp(albedo, icePool, (half)(winter * 0.92));
                        emission = lerp(emission, half3(0.32h, 0.54h, 0.78h) * (half)(_Glow * 0.65), (half)winter);
                    }
                    if (mad > 0.01 || eclipse > 0.01)
                    {
                        half3 darkPool = lerp(half3(0.08h, 0.09h, 0.12h), half3(0.28h, 0.025h, 0.045h), (half)bloodWater);
                        albedo = lerp(albedo, darkPool + half3(sparkle * 0.14h, sparkle * 0.03h, sparkle * 0.04h), (half)saturate(mad * 0.88 + eclipse));
                        emission = lerp(emission, half3(0.28h, 0.015h, 0.035h), (half)bloodWater);
                    }
                    return FbtLitPBR(i.positionCS, i.positionWS, nWS, albedo, 0.0h, lerp(0.94h, 0.78h, (half)winter), emission, (half)lerp(_Opacity, 0.94, winter), i.fogFactor);
                }
            }
            ENDHLSL
        }
    }
}
