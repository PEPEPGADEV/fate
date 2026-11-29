Shader "Fbt/Map/FuyukiSea"
{
    Properties
    {
        _Shallow ("Shallow Color", Color) = (0.16, 0.46, 0.52, 1)
        _Deep ("Deep Color", Color) = (0.04, 0.17, 0.3, 1)
        _WaveA ("Wave A (Normal)", 2D) = "bump" {}
        _WaveB ("Wave B (Normal)", 2D) = "bump" {}
        _ShoreZ ("Shore Z (Fuyuki m)", Float) = -201.0
        _DeepAfter ("Deep After (m)", Float) = 70.0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            TEXTURE2D(_WaveA); SAMPLER(sampler_WaveA);
            TEXTURE2D(_WaveB); SAMPLER(sampler_WaveB);

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
                float _ShoreZ, _DeepAfter;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 fuyukiXZ : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fuyukiXZ = UnityPosToFuyukiXZ(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.fuyukiXZ;
                float t = FbtMapTime();
                float3 a = UnpackNormal(SAMPLE_TEXTURE2D(_WaveA, sampler_WaveA, p * 0.031 + float2(t * 0.011, t * 0.006)));
                float3 b = UnpackNormal(SAMPLE_TEXTURE2D(_WaveB, sampler_WaveB, p * 0.057 + float2(-t * 0.008, t * 0.010)));
                float3 nTS = normalize(lerp(a, b, 0.5));
                float3 nWS = normalize(float3(nTS.x * 0.7, 1.0, -nTS.y * 0.7));
                float depthT = clamp((_ShoreZ - p.y) / max(_DeepAfter, 0.001), 0.0, 1.0);
                half3 albedo = lerp(_Shallow.rgb, _Deep.rgb, (half)depthT);
                return FbtLitPBR(i.positionCS, i.positionWS, nWS, albedo, 0.0h, 0.9h, half3(0.0h, 0.0h, 0.0h), 1.0h, i.fogFactor);
            }
            ENDHLSL
        }
    }
}
