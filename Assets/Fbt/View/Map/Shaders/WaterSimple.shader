Shader "Fbt/Map/WaterSimple"
{
    Properties
    {
        _Shallow ("Shallow Color", Color) = (0.10, 0.42, 0.45, 1)
        _Deep ("Deep Color", Color) = (0.03, 0.16, 0.22, 1)
        _Ripples ("Ripples (Normal)", 2D) = "bump" {}
        _Opacity ("Opacity", Float) = 0.72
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

            TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
                float _Opacity;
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
                float3 first = UnpackNormal(SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p * 0.11 + t * float2(0.012, 0.008)));
                float3 second = UnpackNormal(SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p * 0.23 - t * float2(0.009, 0.014)));
                float3 nTS = normalize(first + second);
                float3 nWS = normalize(float3(nTS.x * 0.6, 1.0, -nTS.y * 0.6));
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float glance = pow(1.0 - saturate(dot(nWS, viewDir)), 3.0);
                half3 albedo = lerp(_Deep.rgb, _Shallow.rgb, (half)(0.55 + 0.45 * first.y));
                half alpha = lerp((half)_Opacity, 0.95h, (half)glance);
                return FbtLitPBR(i.positionCS, i.positionWS, nWS, albedo, 0.0h, 0.92h, half3(0.0h, 0.0h, 0.0h), alpha, i.fogFactor);
            }
            ENDHLSL
        }
    }
}
