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
                float winter = _FbtWinterAmount;
                if (winter > 0.001)
                {
                    half3 winterSea = lerp(half3(0.14h, 0.27h, 0.39h), half3(0.035h, 0.095h, 0.19h), (half)depthT);
                    float iceRim = (1.0 - smoothstep(0.0, 0.18, depthT)) * smoothstep(0.35, 0.75, FbtWinterFbm(i.positionWS.xz * 0.08));
                    winterSea = lerp(winterSea, half3(0.58h, 0.70h, 0.82h), (half)(iceRim * 0.82));
                    albedo = lerp(albedo, winterSea, (half)winter);
                }
                float mad = _FbtMadnessParams.x;
                float eclipse = _FbtMadnessParams.z;
                if (mad > 0.01 || eclipse > 0.01)
                {
                    float darkSea = saturate(smoothstep(0.12, 0.82, mad) * 0.88 + eclipse * 0.55);
                    half3 coldSea = lerp(half3(0.055h, 0.065h, 0.088h), half3(0.018h, 0.022h, 0.034h), (half)depthT);
                    half3 bloodSea = lerp(half3(0.11h, 0.018h, 0.030h), half3(0.032h, 0.006h, 0.012h), (half)depthT);
                    albedo = lerp(albedo, lerp(coldSea, bloodSea, (half)saturate(eclipse * 0.90 + smoothstep(0.55, 0.95, mad) * 0.35)), (half)darkSea);
                }
                return FbtLitPBR(i.positionCS, i.positionWS, nWS, albedo, 0.0h, 0.9h, half3(0.0h, 0.0h, 0.0h), 1.0h, i.fogFactor);
            }
            ENDHLSL
        }
    }
}
