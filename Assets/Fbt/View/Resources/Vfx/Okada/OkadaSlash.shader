Shader "Fbt/OkadaSlash"
{
    Properties
    {
        _BrushTex ("Sumi-E Brush & Noise (R=Streaks, G=FBM, B=Splatter)", 2D) = "white" {}
        [HDR] _CoreColor ("Razor Core Color", Color) = (3.2, 2.4, 1.7, 1)
        [HDR] _MidColor ("Mid Blade Color", Color) = (2.1, 0.16, 0.09, 1)
        [HDR] _EdgeColor ("Outer Aura Color", Color) = (0.95, 0.03, 0.08, 1)
        _InkColor ("Sumi-E Ink Backing", Color) = (0.020, 0.005, 0.014, 0.96)
        _Progress ("Progress (0..1)", Range(0.0, 1.0)) = 0.25
        _Phase ("Time Phase", Float) = 0.0
        _Intensity ("Intensity", Range(0.0, 6.0)) = 1.0
        _PassMode ("Pass Mode (0=Additive HDR, 1=Sumi-E Ink Backing)", Float) = 0.0
        _WaveMode ("Wave Mode (0=Whip Arc, 1=Continuous Flying Crescent)", Float) = 0.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 1
        _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OkadaSlash"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Offset -1, -1
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BrushTex);
            SAMPLER(sampler_BrushTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BrushTex_ST;
                float4 _CoreColor;
                float4 _MidColor;
                float4 _EdgeColor;
                float4 _InkColor;
                float _Progress;
                float _Phase;
                float _Intensity;
                float _PassMode;
                float _WaveMode;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u = IN.uv.x;
                float v = IN.uv.y;
                float p = saturate(_Progress);

                float2 uvBrush1 = float2(u * 1.65 - _Phase * 2.2, v * 2.15);
                float3 b1 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, uvBrush1).rgb;
                float2 uvBrush2 = float2(u * 3.30 - _Phase * 3.6, v * 3.85 + (b1.g - 0.5) * 0.24);
                float3 b2 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, uvBrush2).rgb;

                float rawBristle = b1.r * 0.60 + b2.r * 0.52 - 0.08;
                float bristle = smoothstep(0.18, 0.76, rawBristle);
                float fineBristle = smoothstep(0.32, 0.82, b2.r);
                float fbm = lerp(b1.g, b2.g, 0.45);
                float splatter = b2.b;

                float arcMask;
                float lifeFade;
                float cut;

                if (_WaveMode > 0.5)
                {
                    float endFeather = smoothstep(0.0, 0.14, u) * smoothstep(1.0, 0.86, u);
                    arcMask = endFeather;
                    lifeFade = IN.color.a;
                    cut = 0.18;
                }
                else
                {
                    float headPos = saturate(p * 7.8 + 0.24);
                    float tailPos = smoothstep(0.12, 0.96, p) * 0.94;
                    float arcHead = 1.0 - smoothstep(headPos - 0.07, headPos + 0.015, u);
                    float arcTail = smoothstep(tailPos - 0.18, tailPos + 0.12, u);
                    float endFeather = smoothstep(0.0, 0.16, u) * smoothstep(1.0, 0.90, u);
                    arcMask = arcHead * arcTail * endFeather;
                    lifeFade = (1.0 - smoothstep(0.68, 1.0, p)) * IN.color.a;
                    cut = smoothstep(0.22, 1.0, p) * 0.96;
                }

                float whipBell = pow(max(0.0001, sin(saturate(u) * 3.14159265)), 0.68) * (0.68 + 0.32 * smoothstep(0.0, 0.62, u));
                float vWarp = saturate(v + (fbm - 0.5) * 0.18 * (1.0 - v * 0.68));

                // Wide dramatic Sumi-E black ink silhouette + torn trailing droplets
                float inkInner = lerp(0.72, 0.02, whipBell);
                float inkEnv = smoothstep(inkInner, inkInner + 0.24, vWarp) * smoothstep(1.0, 0.955, v);
                float droplets = smoothstep(0.42, 0.74, splatter)
                    * smoothstep(0.02, 0.62, v) * smoothstep(0.92, 0.42, v) * arcMask;

                // Bold blazing katana cutting edge (reads super punchy on both bright and dark terrain!)
                float edgeWidth = lerp(0.026, 0.062, whipBell);
                float edgeCenter = 0.915;
                float razorEdge = smoothstep(edgeWidth, edgeWidth * 0.18, abs(v - edgeCenter))
                    * smoothstep(0.06, 0.30, u) * smoothstep(1.0, 0.90, u) * arcMask;

                // Rich multi-filament energy ribbons carved by deep black ink grooves
                float f1 = smoothstep(0.115, 0.015, abs(vWarp - 0.74)) * (0.40 + 0.90 * bristle);
                float f2 = smoothstep(0.095, 0.012, abs(vWarp - 0.52)) * (0.18 + 0.95 * bristle);
                float f3 = smoothstep(0.075, 0.010, abs(vWarp - 0.30)) * fineBristle * whipBell;
                float filaments = saturate(f1 + f2 * 0.90 + f3 * 0.78) * arcMask;

                if (_PassMode > 0.5)
                {
                    float inkMask = saturate(inkEnv * (0.56 + 0.72 * bristle) * arcMask + razorEdge * 0.92 + droplets * 1.15);
                    float inkErode = smoothstep(cut - 0.16, cut + 0.14, inkMask * (0.52 + 0.80 * fbm)) * smoothstep(0.0, 0.06, inkMask);
                    float outerOutline = smoothstep(0.935, 0.966, v) * smoothstep(1.0, 0.982, v) * arcMask * (1.0 - smoothstep(0.55, 0.98, p));
                    float alpha = saturate(inkErode * 0.92 + outerOutline * 0.88) * _InkColor.a * lifeFade * 0.78;

                    float underTint = saturate(f1 * 0.60 + f2 * 0.48) * (1.0 - outerOutline);
                    float3 inkCol = lerp(_InkColor.rgb, _EdgeColor.rgb * 0.42, underTint);
                    return half4(inkCol, alpha);
                }

                // Pass 0: Lush saturated ruby-crimson / electric-azure blade body with crisp dark ink valleys + hot razor edge + glowing embers!
                float glowInner = lerp(0.80, 0.22, whipBell);
                float bodyBand = smoothstep(glowInner, glowInner + 0.26, vWarp) * smoothstep(0.975, 0.86, v) * arcMask;
                float carvedBody = bodyBand * (0.20 + 0.85 * pow(max(0.0001, bristle), 1.25));
                float emberSparks = droplets * smoothstep(0.55, 0.85, b1.r) * 1.15;
                float glowMask = saturate(carvedBody * 0.82 + filaments * 0.98 + razorEdge * 1.25 + emberSparks);
                float glowErode = smoothstep(cut - 0.14, cut + 0.16, glowMask * lerp(0.48 + 0.78 * fbm, 1.0, razorEdge * 0.92))
                    * smoothstep(0.0, 0.05, glowMask);

                float bodyHeat = saturate(carvedBody * 0.70 + filaments * 0.78 * pow(max(0.0001, v), 0.55));
                float3 col = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.10, 0.68, bodyHeat));
                float coreHot = saturate(razorEdge * 1.18 * (0.76 + 0.24 * bristle) + f1 * fineBristle * 0.42 + emberSparks * 0.85);
                col = lerp(col, _CoreColor.rgb, smoothstep(0.44, 0.90, coreHot));

                float alpha = saturate((glowErode * (0.64 * carvedBody + 0.88 * filaments) + razorEdge * 0.98 + emberSparks * 0.85) * lifeFade) * 0.84;
                col *= _Intensity * IN.color.rgb;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
