Shader "Fbt/KiraAsbrExplosion"
{
    Properties
    {
        _BaseMap ("Flipbook Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Flipbook ("Cols, Rows, Frame, Crossfade", Vector) = (4, 8, 0, 1)
        _Params ("FireBoost, SmokeOpacity, EdgeSoft, Mode", Vector) = (1.95, 1.0, 0.14, 0)
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent+47"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
            "IgnoreProjector"="True"
        }

        // Single-pass alpha-blended volumetric fire + heavy dark-inked ASBR anime smoke (exp01 / exp02),
        // dust01 alpha-masked debris chunks (mode 2), and firbomsymbol02 3D Stand slash arcs (mode 3).
        Pass
        {
            Name "FireSmokeAlpha"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            float _MapNightShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _Flipbook;
                float4 _Params;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float2 CellUV(float2 uv, float cols, float rows, float idx)
            {
                float total = max(1.0, cols * rows);
                idx = clamp(idx, 0.0, total - 1.0);
                float col = fmod(idx, cols);
                float rowFromTop = floor(idx / cols);
                float rowFromBottom = (rows - 1.0) - rowFromTop;
                float2 safeUv = lerp(float2(0.015, 0.015), float2(0.985, 0.985), saturate(uv));
                return float2((col + safeUv.x) / cols, (rowFromBottom + safeUv.y) / rows);
            }

            half4 SampleFlipbook(float2 uv)
            {
                float cols = max(1.0, _Flipbook.x);
                float rows = max(1.0, _Flipbook.y);
                float maxIdx = cols * rows - 1.0;
                float f = clamp(_Flipbook.z, 0.0, maxIdx);
                float f0 = floor(f);
                float f1 = min(maxIdx, f0 + 1.0);
                float fracF = frac(f) * saturate(_Flipbook.w);

                half4 c0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, CellUV(uv, cols, rows, f0));
                half4 c1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, CellUV(uv, cols, rows, f1));
                return lerp(c0, c1, fracF);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float mode = _Params.w;
                float night = saturate(_MapNightShare);

                // Mode 2: 2x2 ASBR debris/ember shards (dust01.png — white RGB, chunk silhouette in ALPHA!)
                if (mode > 1.5 && mode < 2.5)
                {
                    half4 s = SampleFlipbook(i.uv);
                    float mask = smoothstep(0.08, 0.30, s.a);
                    float alpha = mask * _BaseColor.a;
                    clip(alpha - 0.01);
                    float3 col = _BaseColor.rgb * (0.72 + 0.45 * s.a);
                    col = MixFog(col, i.fogFactor);
                    return half4(col, saturate(alpha));
                }

                // Mode 3: ASBR pink-violet curved Stand slash / impact arc (firbomsymbol02.png — shape in ALPHA!)
                if (mode >= 2.5)
                {
                    half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                    float alpha = saturate(s.a * 1.15) * _BaseColor.a;
                    clip(alpha - 0.015);
                    float3 col = s.rgb * _BaseColor.rgb * max(1.0, _Params.x);
                    col = MixFog(col, i.fogFactor);
                    return half4(col, saturate(alpha));
                }

                // Mode 0: Full 32-frame ASBR exp01 / exp02 volumetric fire-and-smoke flipbook!
                half4 tex = SampleFlipbook(i.uv);

                // Soft circular edge guard so no cell rectangle corner ever clips visibly.
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float edgeSoft = max(0.02, _Params.z);
                float edgeMask = 1.0 - smoothstep(1.0 - edgeSoft, 1.02, r);

                // Razor-crisp cel-shaded anime cloud silhouette preserving hand-drawn dark ink edges!
                float shapedA = pow(saturate(tex.a), 0.82) * smoothstep(0.03, 0.14, tex.a);
                float alpha = saturate(shapedA * 1.08) * edgeMask * _BaseColor.a;
                clip(alpha - 0.015);

                // Preserve authentic hand-painted ASBR coral-orange / hot-magenta / violet fire & pitch-charcoal manga ink!
                float maxC = max(tex.r, max(tex.g, tex.b));
                float minC = min(tex.r, min(tex.g, tex.b));
                float chroma = maxC - minC;
                float lum = dot(tex.rgb, float3(0.30, 0.59, 0.11));
                float fireMask = smoothstep(0.10, 0.32, chroma) * smoothstep(0.22, 0.62, maxC);
                float hotCore = smoothstep(0.42, 0.86, maxC * (0.55 + chroma * 1.40));

                // Deep, electric JoJo anime fire saturation — blazing coral-orange-gold + magenta-crimson without milky bleach!
                float3 satColor = max(0.0, lerp(float3(lum, lum, lum), tex.rgb, 1.46));
                satColor = pow(max(0.0001, satColor), 1.12);
                float gainCap = clamp(_Params.x * 0.58, 0.72, 1.38) * lerp(1.06, 0.90, night);
                float smokeWeight = saturate(_Params.y);

                // Heavy pitch-charcoal & deep plum inked manga smoke on low-chroma billowing clouds!
                float3 inkSmoke = lerp(float3(0.045, 0.035, 0.070), float3(0.20, 0.16, 0.24), saturate(lum * 0.85));
                float3 smokeRgb = lerp(satColor * 0.36, inkSmoke, 0.72 * smokeWeight);

                // Blazing hand-drawn ASBR flame colors with fiery gold-orange core punch!
                float3 fireRgb = satColor * (1.28 + gainCap * (0.62 + 0.72 * hotCore));
                fireRgb += float3(0.55, 0.20, 0.04) * (hotCore * hotCore * gainCap * 0.38);

                float3 rgb = lerp(smokeRgb, fireRgb, fireMask) * _BaseColor.rgb;
                rgb = MixFog(rgb, i.fogFactor);
                return half4(max(0.0, rgb), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
