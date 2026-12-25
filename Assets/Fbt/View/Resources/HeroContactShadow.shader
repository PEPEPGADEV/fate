// Soft procedural MOBA ground contact / blob AO shadow placed under heroes, masters, and units.
// Keeps characters grounded even inside building shadows, at night, or when directional shadows are off.
Shader "Fbt/HeroContactShadow"
{
    Properties
    {
        _BaseColor ("Shadow Color", Color) = (0.025, 0.03, 0.055, 0.46)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HeroContactShadow"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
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
                float2 p = input.uv * 2.0 - 1.0;
                float r2 = dot(p, p);
                if (r2 >= 1.0) discard;

                // Soft Gaussian core right beneath feet + smooth natural edge fade to zero at r = 1.
                float core = exp(-r2 * 3.8);
                float edge = 1.0 - smoothstep(0.45, 1.0, r2);
                half a = (half)(core * edge) * _BaseColor.a;
                if (a <= 0.004h) discard;
                return half4(_BaseColor.rgb, a);
            }
            ENDHLSL
        }
    }
}
