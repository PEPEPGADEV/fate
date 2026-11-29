Shader "Fbt/SelectionRing"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.28, 0.96, 0.48, 0.95)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SelectionRing"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 centered = input.uv * 2.0 - 1.0;
                float r = length(centered);
                if (r > 1.0) discard;

                float aa = max(fwidth(r), 0.004);

                // Subtle dark halo behind the ring keeps bright team colors readable on sunny sidewalks.
                float shadowBand = smoothstep(0.76 - aa, 0.85, r) * (1.0 - smoothstep(0.91, 0.99 + aa, r));
                float shadowAlpha = shadowBand * 0.36 * _BaseColor.a;

                // Crisp primary outer MOBA ring with a luminous centerline.
                float dOuter = abs(r - 0.87);
                float outerRing = 1.0 - smoothstep(0.038 - aa, 0.038 + aa, dOuter);
                float outerCore = 1.0 - smoothstep(0.010 - aa, 0.016 + aa, dOuter);

                // Delicate inner accent hairline + soft inward rim falloff (hollow center shows ground & boots).
                float dInner = abs(r - 0.755);
                float innerLine = (1.0 - smoothstep(0.010 - aa, 0.010 + aa, dInner)) * 0.28;
                float innerGlow = pow(saturate((r - 0.46) / 0.39), 2.4) * (1.0 - smoothstep(0.84, 0.89, r)) * 0.13;

                half3 ringRgb = lerp(_BaseColor.rgb, half3(1.0, 1.0, 1.0), outerCore * 0.38);
                float fgAlpha = saturate(outerRing * 0.94 + innerLine + innerGlow) * _BaseColor.a;

                float outAlpha = fgAlpha + shadowAlpha * (1.0 - fgAlpha);
                if (outAlpha < 0.003) discard;

                half3 shadowRgb = half3(0.02, 0.04, 0.05);
                half3 outRgb = (ringRgb * fgAlpha + shadowRgb * shadowAlpha * (1.0 - fgAlpha)) / outAlpha;
                return half4(outRgb, outAlpha);
            }
            ENDHLSL
        }
    }
}
