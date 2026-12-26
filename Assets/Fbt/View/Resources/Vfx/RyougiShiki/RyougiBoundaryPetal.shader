Shader "Fbt/RyougiBoundaryPetal"
{
    Properties
    {
        _GlowBoost ("Warm Sunlit Luminance", Range(0.5, 2.0)) = 1.02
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
                float2 uv2        : TEXCOORD1; // x = edge softness (0 = crisp midground petal, 1 = dreamy foreground bokeh!)
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float  softness   : TEXCOORD1;
                float4 color      : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.softness = saturate(IN.uv2.x);
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                // Organic notched sakura/camellia petal silhouette (NEVER a boxy confetti rectangle!)
                float2 p = IN.uv * 2.0 - 1.0;
                // Gentle natural petal curve
                p.x += (p.y * p.y - 0.35) * 0.14;
                float ax = abs(p.x);
                float v01 = saturate(p.y * 0.5 + 0.5);

                // Teardrop-wide upper lobe tapering cleanly to petal base, plus delicate sakura cleft notch at tip
                float widthProfile = sin(pow(v01, 0.78) * 3.14159265) * lerp(0.52, 0.96, v01);
                float notch = exp(-ax * ax * 28.0) * smoothstep(0.68, 1.0, v01) * 0.30;
                float d = (ax / max(0.05, widthProfile)) - 1.0 + notch;

                // Foreground bokeh petals get MBAACC's dreamy soft-focus feathered bloom edge!
                float softEdge = lerp(max(fwidth(d), 0.08), 0.42, IN.softness);
                float mask = 1.0 - smoothstep(-softEdge * 0.45, softEdge, d);
                // Soft vertical tip/base fade so bokeh petals never touch quad edges
                mask *= smoothstep(0.0, lerp(0.08, 0.24, IN.softness), v01)
                      * smoothstep(1.0, lerp(0.92, 0.76, IN.softness), v01);
                if (mask <= 0.005) discard;

                // Subtle warm translucent vein & backlit ivory-tip gradient
                float centerVein = exp(-ax * ax * 18.0) * 0.08;
                float3 petalCol = IN.color.rgb * lerp(0.86, 1.06, v01) + centerVein;
                petalCol = max(float3(0.02, 0.02, 0.02), petalCol * _GlowBoost);

                return half4(petalCol, mask * IN.color.a);
            }
            ENDHLSL
        }
    }
}
