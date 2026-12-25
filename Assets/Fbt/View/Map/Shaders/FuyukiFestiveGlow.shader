Shader "Fbt/Map/FuyukiFestiveGlow"
{
    Properties
    {
        _DayIntensity ("Day Intensity", Float) = 1.05
        _NightIntensity ("Night Intensity", Float) = 1.95
        _TwinkleAmp ("Twinkle Amplitude", Range(0, 0.5)) = 0.22
        _IsHalo ("Is Additive Halo", Float) = 0.0
        [HideInInspector] _SrcBlend ("SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+2" }
        Pass
        {
            Name "FestiveGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "FbtMapCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _DayIntensity;
                float _NightIntensity;
                float _TwinkleAmp;
                float _IsHalo;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR; // rgb = linear festive glow color, a = twinkle phase [0..1]
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                if (_IsHalo > 0.5)
                {
                    // Expand camera-facing soft halo quad from center using uv.xy (-1..1 stored via uv - 0.5) * radius encoded in uv2?
                    // Wait: halo quads store corner offset directly in uv0 = (0..1) and radius in positionOS offset -> standard world quad OR camera billboard:
                    // Here positionOS is the bulb center, uv is (cornerX, cornerY) in [-r, +r] world meters!
                    float3 camRight = UNITY_MATRIX_V[0].xyz;
                    float3 camUp = UNITY_MATRIX_V[1].xyz;
                    posWS += camRight * v.uv.x + camUp * v.uv.y;
                    o.uv = sign(v.uv) * 0.5 + 0.5;
                }
                else
                {
                    o.uv = v.uv;
                }
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.color = (half4)v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float fowVis = FbtFogVisibility(i.positionWS);
                if (fowVis <= 0.01) discard;

                float t = FbtMapTime();
                float phase = i.color.a * 62.83185;
                float freq = 1.9 + frac(i.color.a * 17.3) * 2.4;
                float twinkle = (1.0 - _TwinkleAmp) + _TwinkleAmp * (0.5 + 0.5 * sin(t * freq + phase));
                float boost = lerp(_DayIntensity, _NightIntensity, saturate(_MapNightShare));

                // Dim smoothly under Tohno StreetBlackout / BloodEclipse so horror moments stay cohesive.
                float blackoutDim = 1.0 - saturate(_FbtMadnessHeroPos.w * 0.90 + _FbtMadnessParams.z * 0.65);

                half3 rgb = i.color.rgb * (half)(boost * twinkle * fowVis * blackoutDim);

                if (_IsHalo > 0.5)
                {
                    float2 d = (i.uv - 0.5) * 2.0;
                    float r2 = dot(d, d);
                    if (r2 >= 1.0) discard;
                    float falloff = pow(saturate(1.0 - r2), 2.4);
                    // Additive soft halo glow (kept crisp & warm without blowing out bloom).
                    return half4(rgb * (half)(falloff * 0.52), 1.0h);
                }

                float fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
                rgb = MixFog(rgb, fogCoord);
                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
