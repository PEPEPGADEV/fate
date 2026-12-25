Shader "Fbt/OkadaImpaleRip"
{
    Properties
    {
        _BrushTex ("Sumi-E Brush & Noise (R=Streaks, G=FBM, B=Splatter)", 2D) = "white" {}
        // Linear-space calibrated deep arterial blood-crimson (ZERO pink/magenta washout in Unity Linear!)
        _CrimsonA ("Deep Blood Crimson (Linear)", Color) = (0.36, 0.0006, 0.007, 1)
        _CrimsonB ("Oxblood Shadow (Linear)", Color) = (0.042, 0.0002, 0.0015, 1)
        _InkColor ("Solid Sumi-E Black", Color) = (0.003, 0.0008, 0.0012, 1)
        [HDR] _GlareCore ("Razor Core (Linear)", Color) = (3.4, 2.15, 1.85, 1)
        [HDR] _GlareOuter ("Arterial Red Glow (Linear)", Color) = (2.25, 0.014, 0.020, 1)
        _Progress ("Phase Progress (0..1)", Range(0.0, 1.0)) = 0.5
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
        _Phase ("Time Phase", Float) = 0.0
        _Mode ("Mode (0=Crimson Radial, 1=Black Ink Arc, 2=Razor Cut Line, 3=Night Ash, 4=Impale Slash)", Float) = 0.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
        _ZTest ("ZTest", Float) = 8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+70" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OkadaFgoArcadeCut"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BrushTex);
            SAMPLER(sampler_BrushTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BrushTex_ST;
                float4 _CrimsonA;
                float4 _CrimsonB;
                float4 _InkColor;
                float4 _GlareCore;
                float4 _GlareOuter;
                float _Progress;
                float _Alpha;
                float _Phase;
                float _Mode;
                float _SrcBlend;
                float _DstBlend;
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
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float isBg = step(_Mode, 0.5);
            #if UNITY_REVERSED_Z
                float zNdc = lerp(0.9999, 0.0001, isBg);
            #else
                float zNdc = lerp(0.0001, 0.9999, isBg);
            #endif
                OUT.positionCS = float4(IN.positionOS.x * 2.0, IN.positionOS.y * 2.0 * _ProjectionParams.x, zNdc, 1.0);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float p = saturate(_Progress);

                // =========================================================================
                // MODE 0: DEEP ARTERIAL BLOOD-CRIMSON RADIAL SPEED-LINE BACKDROP
                //         (Linear-calibrated rich crimson + bold black-blood radiating streaks)
                // =========================================================================
                if (_Mode < 0.5)
                {
                    float2 center = float2(0.55, 0.48);
                    float2 d = uv - center;
                    d.x *= 1.55;
                    float dist = length(d);
                    float ang = atan2(d.y, d.x);

                    float radialU = frac(ang * 2.8648 + 0.5);
                    float3 b1 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(radialU * 3.8, dist * 0.50 - _Phase * 0.95)).rgb;
                    float3 b2 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(radialU * 9.0 + 0.31, dist * 0.30 - _Phase * 1.65)).rgb;

                    float streaks = smoothstep(0.26, 0.78, b1.r * 0.58 + b2.r * 0.54);
                    float centerDark = smoothstep(0.58, 0.06, dist) * 0.68;
                    float edgeVignette = smoothstep(0.42, 1.25, dist) * 0.65;
                    float darkMix = saturate(streaks * 0.68 + centerDark + edgeVignette);

                    float3 col = lerp(_CrimsonA.rgb, _CrimsonB.rgb, darkMix);
                    col = lerp(col, _InkColor.rgb, smoothstep(0.30, 0.01, dist) * 0.55);
                    return half4(col, _Alpha);
                }

                // =========================================================================
                // MODE 1: BOLD SOLID JET-BLACK SUMI-E CALLIGRAPHY SLASH ARC (Ref Tile 6)
                //         (Strictly upper arc — ZERO bottom wrap ring, ZERO muddy grey halo!)
                // =========================================================================
                if (_Mode < 1.5)
                {
                    float2 c = float2(0.46, 0.34);
                    float2 q = (uv - c) * float2(1.02, 1.48);
                    float r = length(q);
                    float a = atan2(q.y, q.x); // 0 = right, pi/2 = top, pi = left; negative = below!

                    float upperMask = smoothstep(-0.10, 0.10, a);
                    float normA = saturate((a + 0.10) / 3.24);

                    float head = saturate(p * 2.5 + 0.14);
                    float tail = smoothstep(0.42, 1.0, p) * 0.88;
                    float sweepMask = (1.0 - smoothstep(head - 0.07, head + 0.015, normA))
                                    * smoothstep(tail - 0.12, tail + 0.06, normA)
                                    * upperMask;

                    float3 b1 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(normA * 2.5, r * 2.8)).rgb;
                    float3 b2 = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(normA * 6.5 - _Phase * 0.5, r * 5.2)).rgb;

                    float archBell = sin(normA * 3.14159265);
                    float archRadius = lerp(0.46, 0.62, archBell);
                    float halfThick = lerp(0.016, 0.115, pow(max(0.0001, archBell), 0.65));
                    float distArc = abs(r - archRadius) + (b1.g - 0.5) * 0.048;

                    float rawBody = smoothstep(halfThick, halfThick * 0.38, distArc) * (0.76 + 0.50 * b1.r);
                    float inkCore = smoothstep(0.36, 0.54, rawBody);
                    float splatter = smoothstep(0.72, 0.86, b2.b) * smoothstep(halfThick * 1.65, halfThick * 0.60, distArc);
                    float inkMask = saturate((inkCore + splatter) * sweepMask);

                    return half4(_InkColor.rgb, inkMask * _Alpha);
                }

                // =========================================================================
                // MODE 2: ULTRA-SHARP BLOOD-CRIMSON / WHITE RAZOR CUT LINE (Ref Tile 7)
                //         (Thin deadly katana gleam — ZERO full-screen washout!)
                // =========================================================================
                if (_Mode < 2.5)
                {
                    float lineY = 0.53 + (uv.x - 0.5) * 0.045;
                    float dy = abs(uv.y - lineY);

                    float wipeX = saturate(p * 4.8 + 0.22);
                    float xMask = smoothstep(0.03, 0.16, uv.x) * (1.0 - smoothstep(wipeX - 0.08, wipeX + 0.03, uv.x)) * smoothstep(0.98, 0.85, uv.x);
                    float sharpScale = lerp(1.22, 0.65, p);

                    float razorCore = exp(-pow(dy / (0.0019 * sharpScale), 2.0)) * xMask;
                    float innerRed = exp(-pow(dy / (0.0085 * sharpScale), 2.0)) * xMask;
                    float outerRed = exp(-pow(dy / 0.024, 2.0)) * xMask * 0.32;

                    float2 sd = uv - float2(0.56, lineY + 0.003);
                    float starH = exp(-abs(sd.y) * 260.0) * exp(-abs(sd.x) * 14.0);
                    float starV = exp(-abs(sd.x) * 180.0) * exp(-abs(sd.y) * 22.0);
                    float starCore = (starH * 0.9 + starV * 0.75) * lerp(1.3, 0.4, p);

                    float3 col = _GlareOuter.rgb * (innerRed * 1.20 + outerRed)
                               + _GlareCore.rgb * (razorCore * 1.55 + starCore * 1.45);
                    float a = saturate(razorCore + innerRed * 0.80 + outerRed + starCore) * _Alpha;
                    return half4(col, a);
                }

                // =========================================================================
                // MODE 3: DEEP BAKUMATSU NIGHT ATMOSPHERE + BLOOD HORIZON MIST + ASH MOTES
                //         (Linear-calibrated dark mood — ZERO washed-out grey!)
                // =========================================================================
                if (_Mode < 3.5)
                {
                    float2 d = (uv - 0.5) * float2(1.35, 1.0);
                    float vig = smoothstep(0.28, 0.96, length(d)) * 0.74;

                    // Subtle smoky deep oxblood ground mist glow rising softly at the very bottom
                    float3 mistN = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, float2(uv.x * 1.4 - _Phase * 0.08, uv.y * 1.2)).rgb;
                    float lowMist = smoothstep(0.36, 0.0, uv.y) * (0.35 + 0.65 * mistN.g) * 0.24;

                    // Crisp sparse white ash motes drifting gently
                    float motes = 0.0;
                    for (int layer = 0; layer < 2; layer++)
                    {
                        float scale = layer == 0 ? 10.5 : 18.0;
                        float speed = layer == 0 ? 0.20 : 0.11;
                        float2 gridUv = uv * float2(scale * 1.6, scale) + float2(_Phase * speed * 0.85, _Phase * speed);
                        float2 cell = floor(gridUv);
                        float2 f = frac(gridUv);
                        float rnd = Hash21(cell + float2(layer * 37.0, 11.0));
                        if (rnd > 0.82)
                        {
                            float2 pt = float2(Hash21(cell + 3.1), Hash21(cell + 9.7)) * 0.64 + 0.18;
                            float rad = lerp(0.022, 0.048, frac(rnd * 17.3));
                            float dotMask = smoothstep(rad, rad * 0.25, length(f - pt));
                            float twinkle = 0.55 + 0.45 * sin(_Phase * 3.5 + rnd * 25.0);
                            motes = max(motes, dotMask * twinkle * (layer == 0 ? 0.72 : 0.42));
                        }
                    }

                    float3 vigCol = float3(0.002, 0.002, 0.005);
                    float3 mistCol = float3(0.14, 0.001, 0.004);
                    float3 moteCol = float3(0.85, 0.88, 0.96);

                    float baseAlpha = saturate(vig + lowMist);
                    float3 baseRgb = lerp(vigCol, mistCol, saturate(lowMist / max(0.001, baseAlpha)));
                    float outAlpha = saturate(baseAlpha + motes * 0.85) * _Alpha;
                    float3 outRgb = lerp(baseRgb, moteCol, saturate(motes / max(0.001, baseAlpha + motes)));
                    return half4(outRgb, outAlpha);
                }

                // =========================================================================
                // MODE 4: CRISP ANIME IMPALE IMPACT SLASH LINE (no fake pasted black stick!)
                //         Lets Okada's REAL 3D black silhouette & katana dominate the frame!
                // =========================================================================
                {
                    float lineY = 0.52 - (uv.x - 0.5) * 0.08;
                    float dy = abs(uv.y - lineY);
                    float wipeX = saturate(p * 3.8 + 0.15);
                    float xMask = smoothstep(0.04, 0.20, uv.x) * (1.0 - smoothstep(wipeX - 0.10, wipeX + 0.04, uv.x));
                    float fadeOut = 1.0 - smoothstep(0.55, 1.0, p);

                    float razor = exp(-pow(dy / 0.0026, 2.0)) * xMask;
                    float bloodAura = exp(-pow(dy / 0.014, 2.0)) * xMask;
                    float3 col = _GlareOuter.rgb * bloodAura + _GlareCore.rgb * razor * 1.4;
                    return half4(col, saturate(razor + bloodAura * 0.75) * fadeOut * _Alpha);
                }
            }
            ENDHLSL
        }
    }
}
