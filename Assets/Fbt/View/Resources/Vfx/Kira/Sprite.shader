Shader "Fbt/KiraSprite"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _GlowColor ("HDR Rim & Gold Glow (A = Strength)", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+49"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "KiraSpriteTransparent"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _GlowColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float alpha = saturate(tex.a * _BaseColor.a);
                float glowAmt = saturate(_GlowColor.a);

                if (glowAmt > 0.001)
                {
                    const float2 off1 = float2(0.018, 0.018);
                    const float2 off2 = float2(0.036, 0.036);
                    float aN = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv + float2(0.0, off1.y))).a;
                    float aS = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv - float2(0.0, off1.y))).a;
                    float aE = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv + float2(off1.x, 0.0))).a;
                    float aW = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv - float2(off1.x, 0.0))).a;
                    float aNE = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv + off2 * 0.7071)).a;
                    float aNW = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv + float2(-off2.x, off2.y) * 0.7071)).a;
                    float aSE = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv + float2(off2.x, -off2.y) * 0.7071)).a;
                    float aSW = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(IN.uv - off2 * 0.7071)).a;

                    float nearMax = max(max(aN, aS), max(aE, aW));
                    float farAvg = (aN + aS + aE + aW + aNE + aNW + aSE + aSW) * 0.125;
                    float nearMin = min(min(aN, aS), min(aE, aW));

                    float innerRim = saturate(tex.a - nearMin) * tex.a;
                    float outerHalo = saturate(max(nearMax * 0.85, farAvg * 1.15) - tex.a * 0.85);
                    float uvSafe = smoothstep(0.0, 0.045, min(min(IN.uv.x, 1.0 - IN.uv.x), min(IN.uv.y, 1.0 - IN.uv.y)));
                    outerHalo *= uvSafe;

                    float outAlpha = saturate(max(alpha, outerHalo * _BaseColor.a * glowAmt * 0.74));
                    if (outAlpha <= 0.004) discard;

                    float luma = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                    float goldPeak = smoothstep(0.36, 0.90, luma);
                    float3 baseRgb = tex.rgb * _BaseColor.rgb;
                    float3 emissive = _GlowColor.rgb * glowAmt * (goldPeak * 0.26 + innerRim * 0.56);
                    float3 haloRgb = _GlowColor.rgb * (0.72 * glowAmt);

                    float bodyMask = saturate(tex.a * 1.15);
                    float3 rgb = lerp(haloRgb, baseRgb + emissive, bodyMask);
                    rgb = MixFog(rgb, IN.fogFactor);
                    return half4(rgb, outAlpha);
                }

                if (alpha <= 0.004) discard;
                float3 rgb = tex.rgb * _BaseColor.rgb;
                rgb = MixFog(rgb, IN.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
