Shader "Fbt/KiraDetonation"
{
    Properties
    {
        _MainTex ("ASBR Explosion Flipbook", 2D) = "white" {}
        // _Burst = (age 0..1, cols, rows, hdrBoost)
        _Burst ("Age, Cols, Rows, Boost", Vector) = (0.25, 8, 4, 1.65)
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+46"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "KiraExplosionFlipbook"
            Blend One OneMinusSrcAlpha, Zero One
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

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _Burst;
                float4 _BaseColor;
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

            half4 SampleCell(float2 localUv, float frameIdx, float cols, float rows)
            {
                float total = max(1.0, cols * rows);
                float idx = clamp(frameIdx, 0.0, total - 1.0);
                float col = fmod(idx, cols);
                float rowFromTop = floor(idx / cols);
                float rowFromBottom = (rows - 1.0) - rowFromTop;
                float2 insetUv = lerp(0.015, 0.985, saturate(localUv));
                float2 sheetUv = float2((col + insetUv.x) / cols, (rowFromBottom + insetUv.y) / rows);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sheetUv);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float t = saturate(_Burst.x);
                float cols = max(1.0, _Burst.y);
                float rows = max(1.0, _Burst.z);
                float hdrBoost = max(0.5, _Burst.w);
                float night = saturate(_MapNightShare);

                float totalFrames = cols * rows;
                float usableFrames = rows > 5.0 ? (totalFrames - 2.0) : (totalFrames - 1.0);
                float framePos = pow(t, 0.88) * usableFrames;
                float f0 = floor(framePos);
                float f1 = min(usableFrames, f0 + 1.0);
                float fracF = framePos - f0;

                half4 s0 = SampleCell(IN.uv, f0, cols, rows);
                half4 s1 = SampleCell(IN.uv, f1, cols, rows);
                half4 tex = lerp(s0, s1, fracF);

                float2 c = IN.uv * 2.0 - 1.0;
                float border = smoothstep(1.0, 0.88, max(abs(c.x), abs(c.y)));
                float endFade = 1.0 - smoothstep(0.84, 1.0, t);
                float alpha = saturate(tex.a * border * endFade * _BaseColor.a);
                if (alpha <= 0.003) return half4(0, 0, 0, 0);

                // Preserve rich anime coral-orange / pink-magenta / violet fire saturation AND crisp inked manga outlines!
                float maxC = max(tex.r, max(tex.g, tex.b));
                float minC = min(tex.r, min(tex.g, tex.b));
                float chroma = maxC - minC;
                float fireMask = smoothstep(0.12, 0.38, chroma) * smoothstep(0.32, 0.72, maxC);

                // Boost vibrant chroma slightly so ACES keeps the orange-pink-violet JoJo fire punchy instead of pastel!
                float3 satColor = lerp(float3(maxC, maxC, maxC), tex.rgb, 1.24);
                float earlyFlash = pow(saturate(1.0 - t * 1.75), 1.6);
                float fireGain = 1.0 + fireMask * (hdrBoost * (0.42 + 0.55 * earlyFlash) * lerp(1.05, 0.90, night));

                // Deepen dark manga smoke & warm late cooling embers slightly so late frames stay soot-inked crimson-magenta (never cool blue).
                float smokeMask = (1.0 - fireMask) * lerp(0.85, 1.0, night);
                float3 rgb = max(0.0, satColor) * _BaseColor.rgb * fireGain;
                float lateCool = smoothstep(0.42, 0.85, t);
                rgb.b *= lerp(1.0, 0.76, lateCool);
                rgb.r *= lerp(1.0, 1.10, lateCool * fireMask);
                rgb = lerp(rgb, rgb * 0.72, smokeMask * 0.42);

                float3 premulRgb = rgb * alpha;
                premulRgb = MixFogColor(premulRgb, unity_FogColor.rgb * alpha, IN.fogFactor);
                return half4(premulRgb, alpha);
            }
            ENDHLSL
        }
    }
}
