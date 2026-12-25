Shader "Fbt/Map/Backdrop"
{
    Properties
    {
        _InnerRect ("Inner Rect", Vector) = (0, 0, 0, 0)
        _FadeMeters ("Fade Meters", Float) = 60.0
        _NearColor ("Near Color", Color) = (0.10, 0.14, 0.09, 1)
        _FarColor ("Far Color", Color) = (0.02, 0.03, 0.035, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _InnerRect;
                float _FadeMeters;
                half4 _NearColor;
                half4 _FarColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 worldXZ : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                o.worldXZ = UnityPosToFuyukiXZ(posWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 outside = max(max(_InnerRect.xy - i.worldXZ, i.worldXZ - _InnerRect.zw), float2(0.0, 0.0));
                float away = length(outside);
                half3 col = lerp(_NearColor.rgb, _FarColor.rgb, (half)smoothstep(0.0, _FadeMeters, away));
                float winter = _FbtWinterAmount;
                if (winter > 0.001)
                {
                    // Snow-covered winter outskirts skirt fading cleanly into daytime/nighttime winter fog.
                    half3 dayNear = half3(0.46h, 0.54h, 0.66h);
                    half3 dayFar = half3(0.34h, 0.43h, 0.56h);
                    half3 nightNear = half3(0.055h, 0.085h, 0.145h);
                    half3 nightFar = half3(0.025h, 0.042h, 0.085h);
                    half3 wNear = lerp(dayNear, nightNear, (half)_MapNightShare);
                    half3 wFar = lerp(dayFar, nightFar, (half)_MapNightShare);
                    half3 winterBg = lerp(wNear, wFar, (half)smoothstep(0.0, _FadeMeters, away));
                    col = lerp(col, winterBg, (half)winter);
                }
                float mad = saturate(_FbtMadnessParams.x + _FbtMadnessParams.z * 0.65);
                if (mad > 0.01)
                {
                    half3 nightVoid = lerp(half3(0.018h, 0.022h, 0.040h), half3(0.012h, 0.006h, 0.020h), (half)smoothstep(0.45, 0.95, mad));
                    col = lerp(col, nightVoid, (half)smoothstep(0.08, 0.72, mad));
                }
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
