Shader "Fbt/QteMindscapeSilhouette"
{
    Properties
    {
        _BaseColor ("Silhouette Color", Color) = (0.015, 0.012, 0.024, 1.0)
        _RimColor ("Moon Rim Color", Color) = (1.0, 0.12, 0.24, 1.0)
        _CrackColor ("Crack Accent Color", Color) = (0.24, 0.88, 1.0, 1.0)
        _Params ("x=RimInt, y=CrackInt, z=Time, w=Height", Vector) = (1.2, 0.4, 0.0, 16.0)
        _MoonPosWS ("Moon World Pos", Vector) = (0, -245.5, -378, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "QteMindscapeSilhouette"
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _RimColor;
                float4 _CrackColor;
                float4 _Params;
                float4 _MoonPosWS;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 posOS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - IN.posWS);
                float3 toMoon = normalize(_MoonPosWS.xyz - IN.posWS);

                float fresnel = pow(1.0 - saturate(dot(N, V)), 2.8);
                float moonWrap = saturate(dot(N, toMoon) * 0.65 + 0.35);

                // Smooth fade out at base and extreme apex into pure void black
                float baseFade = smoothstep(0.0, 2.2, IN.posOS.y);
                float topFade = 1.0 - smoothstep(_Params.w * 0.72, _Params.w * 1.15, IN.posOS.y);
                float hMask = baseFade * topFade;

                // Subtle thin glowing fracture vein running vertically along silhouette edge
                float veinWave = sin(IN.posOS.y * 1.65 + IN.posOS.x * 2.4 + _Params.z * 0.4);
                float vein = exp(-abs(IN.uv.x - (0.5 + veinWave * 0.16)) * 34.0);
                float veinPulse = 0.6 + 0.4 * sin(_Params.z * 2.8 + IN.posOS.y * 0.7);

                float3 col = _BaseColor.rgb * baseFade;
                col += _RimColor.rgb * (fresnel * (0.28 + 0.95 * moonWrap) * _Params.x * hMask);
                col += _CrackColor.rgb * (vein * _Params.y * veinPulse * hMask);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
