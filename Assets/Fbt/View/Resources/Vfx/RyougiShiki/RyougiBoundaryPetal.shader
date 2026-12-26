Shader "Fbt/RyougiBoundaryPetal"
{
    Properties
    {
        _GlowBoost ("Alabaster Backlit Luminance", Range(0.5, 2.0)) = 1.05
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+25"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RyougiBoundaryPetal"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _GlowBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                // Delicate falling sakura petal / pale ash fleck drifting across the stark white boundary
                float2 p = IN.uv * 2.0 - 1.0;
                float ax = abs(p.x);
                float widthProfile = sin(saturate(p.y * 0.5 + 0.5) * 3.14159265) * lerp(0.60, 0.90, saturate(0.5 - p.y * 0.45));
                float d = (ax / max(0.06, widthProfile)) - 1.0;
                float fw = max(fwidth(d), 0.045);
                float mask = 1.0 - smoothstep(-fw, fw, d);
                if (mask <= 0.004) discard;

                float tipGrad = saturate(p.y * 0.5 + 0.5);
                float edgeDark = smoothstep(0.68, 0.98, abs(d + 1.0)) * 0.14;
                float3 petalCol = IN.color.rgb * lerp(0.88, 1.08, tipGrad) - float3(0.08, 0.09, 0.11) * edgeDark;
                petalCol = max(float3(0.02, 0.02, 0.03), petalCol * _GlowBoost);

                return half4(petalCol, mask * IN.color.a);
            }
            ENDHLSL
        }
    }
}
